// Owner: rooms-hub.

using System.Threading.RateLimiting;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Features.Rooms;

/// <summary>POST /api/rooms (body CreateRoom) → 201 RoomCreated. 400 invalid (grade/quizMinutes ranges),
/// 400 dpaRequired (dpaAccepted false), 429 rateLimited (too many creations from one client address),
/// 503 unavailable (Game:MaxRooms live rooms). Calls RoomRegistry.CreateAsync. (The record CreateRoom is the body.)</summary>
public sealed class CreateRoomEndpoint : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/api/rooms", Handle);

    // [FromServices]: explicit, so route inference never mistakes the registry for a second body.
    internal static async Task<Results<Created<RoomCreated>, ProblemHttpResult>> Handle(
        CreateRoom body, HttpContext http, [FromServices] RoomRegistry registry, [FromServices] RoomCreateLimiter limiter,
        CancellationToken ct)
    {
        // The validation filter (DataAnnotations) normally rejects these first; kept for direct calls.
        if (body.Grade is < 7 or > 9 || body.QuizMinutes is < 10 or > 25)
            return Problems.Create(StatusCodes.Status400BadRequest, ProblemCodes.Invalid, "Neplatné nastavení hodiny.");
        if (!body.DpaAccepted)
            return Problems.Create(StatusCodes.Status400BadRequest, ProblemCodes.DpaRequired,
                "Před spuštěním hry je potřeba potvrdit zpracování údajů.");
        if (!limiter.TryAcquire(http.Connection.RemoteIpAddress?.ToString(), out var retryAfter))
        {
            // Contract v1.3: retryAfter in the body and the same value in the Retry-After header.
            http.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests,
                title: "Z této sítě vzniklo příliš mnoho hodin. Zkuste to za chvíli.",
                extensions: new Dictionary<string, object?> { ["code"] = ProblemCodes.RateLimited, ["retryAfter"] = retryAfter });
        }

        try
        {
            var created = await registry.CreateAsync(body, ct);
            return TypedResults.Created($"/api/rooms/{created.Code}", created);
        }
        catch (RoomLimitException)
        {
            return Problems.Create(StatusCodes.Status503ServiceUnavailable, ProblemCodes.Unavailable,
                "Server je plný. Zkuste to za pár minut.");
        }
    }
}

/// <summary>Per client address token bucket for POST /api/rooms (Game:RoomCreatesPerMinute, 0 = off). Addresses
/// live only in this process's memory (idle buckets are dropped by the limiter) and are never logged.</summary>
public sealed class RoomCreateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string>? _limiter;

    public RoomCreateLimiter(IOptions<GameOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var perMinute = options.Value.RoomCreatesPerMinute;
        if (perMinute <= 0)
            return;
        _limiter = PartitionedRateLimiter.Create<string, string>(address => RateLimitPartition.GetTokenBucketLimiter(address,
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = perMinute,
                TokensPerPeriod = perMinute,
                ReplenishmentPeriod = Period,
                QueueLimit = 0,
                AutoReplenishment = true,
            }), StringComparer.Ordinal);
    }

    /// <summary>Refill period of a bucket: the fallback wait when the lease carries no RetryAfter metadata.</summary>
    internal static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    public bool TryAcquire(string? clientAddress) => TryAcquire(clientAddress, out _);

    /// <summary>Takes one creation token. When refused, <paramref name="retryAfterSeconds"/> is the wait in whole
    /// seconds (≥ 1) the limiter suggests, else one refill period.</summary>
    public bool TryAcquire(string? clientAddress, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        if (_limiter is null)
            return true;
        using var lease = _limiter.AttemptAcquire(clientAddress ?? "local");
        if (lease.IsAcquired)
            return true;
        var wait = lease.TryGetMetadata(MetadataName.RetryAfter, out var ra) && ra > TimeSpan.Zero ? ra : Period;
        retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
        return false;
    }

    public void Dispose() => _limiter?.Dispose();
}
