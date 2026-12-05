using System.Threading.RateLimiting;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Features.Check;

/// <summary>Section <c>Check</c>. Limits are global (per replica), never per client: no IPs are kept.</summary>
public sealed class CheckOptions
{
    public const string Section = "Check";
    /// <summary>AI calls running at once (check + ask together).</summary>
    public int MaxConcurrent { get; set; } = 4;
    /// <summary>Requests waiting for a slot; beyond that → 429.</summary>
    public int QueueLimit { get; set; } = 8;
    /// <summary>Requests per minute per replica (protects the shared 600k tokens/min budget: a check costs ~5–8k tokens).</summary>
    public int RequestsPerMinute { get; set; } = 15;
    /// <summary>Minimum cosine similarity for an article to be cited in /ask <c>sources</c>
    /// (keyword-fallback hits are never cited).</summary>
    public double AskMinSourceScore { get; set; } = 0.35;
}

/// <summary>Built-in rate limiters (System.Threading.RateLimiting) used directly, without the middleware:
/// a token bucket (requests/min) and a concurrency limit with a small queue.</summary>
public sealed class CheckLimiter : IDisposable
{
    private readonly TokenBucketRateLimiter _rate;
    private readonly ConcurrencyLimiter _concurrency;

    public CheckLimiter(IOptions<CheckOptions> options)
    {
        var o = options.Value;
        _rate = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = Math.Max(1, o.RequestsPerMinute),
            TokensPerPeriod = Math.Max(1, o.RequestsPerMinute),
            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
        _concurrency = new ConcurrencyLimiter(new ConcurrencyLimiterOptions
        {
            PermitLimit = Math.Max(1, o.MaxConcurrent),
            QueueLimit = Math.Max(0, o.QueueLimit),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        });
    }

    /// <summary>Seconds a client should wait when the slot queue (not the per-minute budget) is full.</summary>
    public const int QueueFullRetryAfterSeconds = 10;

    /// <summary>A held slot, or a refusal carrying how long to wait (429 retryAfter). Dispose the slot when done.</summary>
    public async Task<CheckSlot> TryAcquireAsync(CancellationToken ct)
    {
        using var rate = _rate.AttemptAcquire();
        if (!rate.IsAcquired)
        {
            var wait = rate.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromMinutes(1);
            return CheckSlot.Refused(CheckProblems.ClampRetryAfter(wait));
        }
        var lease = await _concurrency.AcquireAsync(1, ct);
        if (lease.IsAcquired)
            return new CheckSlot(lease, 0);
        lease.Dispose();
        return CheckSlot.Refused(QueueFullRetryAfterSeconds);
    }

    public void Dispose()
    {
        _rate.Dispose();
        _concurrency.Dispose();
    }
}

/// <summary>The result of <see cref="CheckLimiter.TryAcquireAsync"/>: a held lease, or a refusal with retryAfter seconds.</summary>
public readonly record struct CheckSlot(RateLimitLease? Lease, int RetryAfterSeconds) : IDisposable
{
    public bool Acquired => Lease is not null;
    public static CheckSlot Refused(int retryAfterSeconds) => new(null, retryAfterSeconds);
    public void Dispose() => Lease?.Dispose();
}

public static class CheckSetup
{
    /// <summary>The AI check slice: LLM client, RAG (vectors + background indexer), limiter, analyzer. Idempotent.
    /// Endpoints are mapped by MapFeatures; until this is registered they answer 503 aiUnavailable.</summary>
    public static IServiceCollection AddHacekCheck(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHacekVectors(configuration);
        if (services.Any(d => d.ServiceType == typeof(CheckLimiter)))
            return services;
        services.AddOptions<CheckOptions>().Bind(configuration.GetSection(CheckOptions.Section));
        services.AddSingleton<CheckLimiter>();
        services.AddTransient<CheckAnalyzer>();
        return services;
    }
}

/// <summary>Problems of the check endpoints (Czech titles for the UI, codes per openapi.yaml).</summary>
public static class CheckProblems
{
    public static IResult AiUnavailable() => Problems.Create(StatusCodes.Status503ServiceUnavailable, ProblemCodes.AiUnavailable,
        "Kontrola je nedostupná", "Kontrola pomocí AI teď nefunguje. Zkus to později.");

    /// <summary>Wait suggested when the upstream model itself is rate limited (its window is short).</summary>
    public const int UpstreamRetryAfterSeconds = 20;

    /// <summary>429 rateLimited with <c>retryAfter</c> in the body (contract v1.2) and the same value in Retry-After.</summary>
    public static IResult RateLimited(int retryAfterSeconds)
    {
        var seconds = Math.Clamp(retryAfterSeconds, 1, 300);
        var problem = TypedResults.Problem(detail: "Kontrolu teď používá moc lidí naráz. Zkus to za chvíli.",
            statusCode: StatusCodes.Status429TooManyRequests, title: "Příliš mnoho požadavků",
            extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.RateLimited, ["retryAfter"] = seconds });
        return new RetryAfterResult(problem, seconds);
    }

    internal static int ClampRetryAfter(TimeSpan wait) => Math.Clamp((int)Math.Ceiling(wait.TotalSeconds), 1, 300);

    private sealed class RetryAfterResult(IResult inner, int seconds) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return inner.ExecuteAsync(httpContext);
        }
    }

    public static IResult TooLarge() => Problems.Create(StatusCodes.Status413PayloadTooLarge, ProblemCodes.TooLarge,
        "Soubor je moc velký", "Obrázek může mít nejvýš 5 MB.");

    public static IResult UnsupportedMedia() => Problems.Create(StatusCodes.Status415UnsupportedMediaType, ProblemCodes.UnsupportedMedia,
        "Nepodporovaný formát", "Pošli obrázek PNG nebo JPEG.");

    public static IResult Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] }, title: "Neplatný požadavek",
            extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.Invalid });

    public static IResult FromLlm(LlmUnavailableException ex) => ex.RateLimited ? RateLimited(UpstreamRetryAfterSeconds) : AiUnavailable();
}
