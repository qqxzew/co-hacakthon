namespace Hacek.Api.Infrastructure.Llm;

public enum LlmRole { System, User, Assistant }

/// <summary>One content part: text, or an image sent inline as a data URL (never a URL we host).</summary>
public sealed record LlmPart(string? Text, ReadOnlyMemory<byte> Image = default, string? ImageMediaType = null)
{
    public static LlmPart FromText(string text) => new(text);
    public static LlmPart FromImage(ReadOnlyMemory<byte> bytes, string mediaType) => new(null, bytes, mediaType);
    public bool IsImage => ImageMediaType is not null;
}

public sealed record LlmMessage(LlmRole Role, IReadOnlyList<LlmPart> Parts)
{
    public static LlmMessage System(string text) => new(LlmRole.System, [LlmPart.FromText(text)]);
    public static LlmMessage User(string text) => new(LlmRole.User, [LlmPart.FromText(text)]);
    public static LlmMessage Assistant(string text) => new(LlmRole.Assistant, [LlmPart.FromText(text)]);
}

/// <summary>Which configured model a call uses.</summary>
public enum LlmModelKind { Chat, Vision }

public sealed record LlmChatRequest(
    IReadOnlyList<LlmMessage> Messages,
    LlmModelKind Model = LlmModelKind.Chat,
    int MaxTokens = 1200,
    double Temperature = 0.2,
    /// <summary>Ask for a JSON object (OpenAI <c>response_format: json_object</c>).</summary>
    bool JsonMode = false);

/// <summary>The model can't be used right now: not configured, unreachable, timed out, 5xx, or out of
/// retries on 429. Endpoints map it to 503 aiUnavailable (or 429 rateLimited when <see cref="RateLimited"/>).
/// The message never contains request or response bodies.</summary>
public sealed class LlmUnavailableException(string message, bool rateLimited = false, Exception? inner = null)
    : Exception(message, inner)
{
    public bool RateLimited { get; } = rateLimited;
}

public interface ILlmClient
{
    /// <summary>False when no API key is configured or the chat circuit is open after a recent outage.
    /// Endpoints check it first so an outage answers 503 fast instead of waiting for a timeout.</summary>
    bool IsAvailable { get; }

    /// <summary>Like <see cref="IsAvailable"/>, for one model kind (each has its own outage circuit).</summary>
    bool IsAvailableFor(LlmCircuitKind kind) => IsAvailable;

    /// <summary>Embedding model name; part of the chunk hash so a model switch re-embeds everything.</summary>
    string EmbeddingModel { get; }

    Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct);

    /// <summary>Streams content deltas (SSE from the provider). Throws <see cref="LlmUnavailableException"/>
    /// before the first delta or mid-stream.</summary>
    IAsyncEnumerable<string> StreamChatAsync(LlmChatRequest request, CancellationToken ct);

    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken ct);
}
