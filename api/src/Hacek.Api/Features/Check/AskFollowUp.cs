using System.Text.Json;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Hacek.Api.Features.Check;

/// <summary>
/// POST /api/check/ask → text/event-stream of CheckAskChunk (<c>data: {json}\n\n</c>), the last with done=true.
/// Stateless: the client sends the check result and the conversation. Answers only from RAG sources; the final
/// chunk lists the article slugs used. Errors before the first token are Problems (429/503); after it, a final
/// chunk with <c>error</c>. Nothing is logged or stored.
/// </summary>
public sealed class AskFollowUp : IEndpoint
{
    public const int MaxMessages = 10;
    public const int MaxContentChars = 1000;
    public const int MaxContextChars = 4000;
    public const int MaxSources = 3;

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/api/check/ask", Handle);

    public static async Task<IResult> Handle(HttpContext context, CheckAskRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } invalid)
            return invalid;

        var llm = context.RequestServices.GetService<ILlmClient>();
        var search = context.RequestServices.GetService<IVectorSearch>();
        var limiter = context.RequestServices.GetService<CheckLimiter>();
        if (llm is null || search is null || limiter is null || !llm.IsAvailableFor(LlmCircuitKind.Chat))
            return CheckProblems.AiUnavailable();

        using var slot = await limiter.TryAcquireAsync(ct);
        if (!slot.Acquired)
            return CheckProblems.RateLimited(slot.RetryAfterSeconds);

        var question = request.Messages[^1].Content;
        var ctxText = request.Context.ExtractedText;
        var hits = await search.SearchAsync($"{question}\n{(ctxText.Length > 1000 ? ctxText[..1000] : ctxText)}", VectorSearch.DefaultTopK, ct);
        // Cite only strong vector hits; keyword-fallback hits are too weak to claim the answer came from them.
        var minScore = context.RequestServices.GetService<IOptions<CheckOptions>>()?.Value.AskMinSourceScore ?? 0.35;
        var sources = hits.Where(h => h.Chunk.SourceKind == RagSourceKinds.Article && !h.Keyword && h.Score >= minScore)
            .Select(h => h.Chunk.Source).Distinct(StringComparer.Ordinal).Take(MaxSources).ToList();

        var messages = new List<LlmMessage>
        {
            LlmMessage.System(CheckPrompts.Ask),
            LlmMessage.System(CheckPrompts.AskContext(hits, request.Context, MaxContextChars)),
        };
        messages.AddRange(request.Messages.Select(m =>
            m.Role == CheckAskRole.User ? LlmMessage.User(m.Content) : LlmMessage.Assistant(m.Content)));
        var llmRequest = new LlmChatRequest(messages, LlmModelKind.Chat, MaxTokens: 600, Temperature: 0.3);

        await using var stream = llm.StreamChatAsync(llmRequest, ct).GetAsyncEnumerator(ct);
        bool hasFirst;
        try
        {
            hasFirst = await stream.MoveNextAsync();
        }
        catch (LlmUnavailableException ex)
        {
            return CheckProblems.FromLlm(ex);
        }

        var response = context.Response;
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = "text/event-stream; charset=utf-8";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";
        context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        // Same serializer as JSON responses (HacekJson + ASP.NET's relaxed encoder: Czech stays readable).
        var json = context.RequestServices.GetService<IOptions<HttpJsonOptions>>()?.Value.SerializerOptions ?? HacekJson.Options;
        var buffer = new SentenceBuffer(ctxText);
        var answer = new System.Text.StringBuilder();
        try
        {
            if (hasFirst)
            {
                answer.Append(stream.Current);
                await WriteAsync(response, new CheckAskChunk(buffer.Push(stream.Current), false), json, ct, skipEmpty: true);
                while (await stream.MoveNextAsync())
                {
                    if (answer.Length < 8000)
                        answer.Append(stream.Current);
                    await WriteAsync(response, new CheckAskChunk(buffer.Push(stream.Current), false), json, ct, skipEmpty: true);
                }
            }
            // An "I don't know for sure" answer didn't come from the sources: don't cite them.
            var cited = IsUnsure(answer.ToString()) ? [] : sources;
            await WriteAsync(response, new CheckAskChunk(buffer.Flush(), true, Sources: cited), json, ct);
        }
        catch (LlmUnavailableException ex)
        {
            await WriteAsync(response, new CheckAskChunk(buffer.Flush(), false), json, ct, skipEmpty: true);
            await WriteAsync(response, new CheckAskChunk("", true,
                Error: ex.RateLimited ? CheckAskError.RateLimited : CheckAskError.AiUnavailable), json, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Client went away.
        }
        return Results.Empty;
    }

    public static bool IsUnsure(string answer)
    {
        var folded = SafetyFilter.Fold(answer);
        return folded.Contains("nevim jiste", StringComparison.Ordinal) || folded.Contains("nevim to jiste", StringComparison.Ordinal)
               || folded.Contains("nevim to presne", StringComparison.Ordinal) || folded.Contains("nevim presne", StringComparison.Ordinal);
    }

    public static IResult? Validate(CheckAskRequest request)
    {
        if (request.Messages is not { Count: >= 1 and <= MaxMessages })
            return CheckProblems.Invalid("messages", $"Pošli 1 až {MaxMessages} zpráv.");
        for (var i = 0; i < request.Messages.Count; i++)
        {
            var content = request.Messages[i].Content;
            if (string.IsNullOrWhiteSpace(content) || content.Length > MaxContentChars)
                return CheckProblems.Invalid($"messages[{i}].content", $"Zpráva musí mít 1 až {MaxContentChars} znaků.");
        }
        if (request.Messages[^1].Role != CheckAskRole.User)
            return CheckProblems.Invalid("messages", "Poslední zpráva musí být otázka uživatele.");
        return null;
    }

    private static async Task WriteAsync(HttpResponse response, CheckAskChunk chunk, JsonSerializerOptions options, CancellationToken ct, bool skipEmpty = false)
    {
        if (skipEmpty && chunk.Delta.Length == 0 && !chunk.Done)
            return;
        await response.WriteAsync($"data: {JsonSerializer.Serialize(chunk, options)}\n\n", ct);
        await response.Body.FlushAsync(ct);
    }
}
