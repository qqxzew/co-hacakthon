using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Infrastructure.Config;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Llm;

/// <summary>Tuning for the LLM client (section <c>Llm</c>, next to <see cref="LlmOptions"/>).</summary>
public sealed class LlmRuntimeOptions
{
    /// <summary>Whole-call timeout for chat/vision (non-streaming) and time-to-first-byte for streaming.</summary>
    public int ChatTimeoutSeconds { get; set; } = 60;
    public int EmbeddingTimeoutSeconds { get; set; } = 30;
    /// <summary>Expected embedding size; must match the pgvector column (Chunk.EmbeddingDimensions).</summary>
    public int EmbeddingDim { get; set; } = 2560;
    /// <summary>After an outage (unreachable, timeout, 5xx, 401) calls to that model kind fail fast for this long.</summary>
    public int CircuitOpenSeconds { get; set; } = 20;
    /// <summary>Consecutive failures (per model kind) before the circuit opens; a bad key (401/403) opens it at once.</summary>
    public int CircuitFailureThreshold { get; set; } = 2;
    /// <summary>Tries on HTTP 429 (exponential backoff); the budget is shared with the team's coding agents.</summary>
    public int MaxAttempts { get; set; } = 3;
    /// <summary>Base backoff in ms (1 s, 2 s, ...). Tests set it to 0.</summary>
    public int BackoffBaseMs { get; set; } = 1000;
}

/// <summary>Which provider endpoint/model a circuit guards. Each has its own outage state, so a down
/// embedding model (background indexer retries) never blocks chat, and one slow vision call never blocks /ask.</summary>
public enum LlmCircuitKind { Chat, Vision, Embedding }

/// <summary>Outage state per <see cref="LlmCircuitKind"/>, shared by the transient typed clients. A circuit opens
/// after <see cref="LlmRuntimeOptions.CircuitFailureThreshold"/> consecutive failures (timeouts, 5xx, unreachable),
/// or at once on a bad key (401/403). Any success closes it and resets the count.</summary>
public sealed class LlmCircuit(IOptions<LlmRuntimeOptions> options, TimeProvider time)
{
    private sealed class State
    {
        public long OpenUntilTicks;
        public int Failures;
    }

    private readonly State[] _states = [new(), new(), new()];

    private State Of(LlmCircuitKind kind) => _states[(int)kind];

    public bool IsOpen(LlmCircuitKind kind) => time.GetTimestamp() < Interlocked.Read(ref Of(kind).OpenUntilTicks);

    /// <summary>Counts a failure; opens the circuit once the threshold is reached (or at once when <paramref name="immediate"/>).</summary>
    public void Fail(LlmCircuitKind kind, bool immediate = false)
    {
        var state = Of(kind);
        var failures = Interlocked.Increment(ref state.Failures);
        if (immediate || failures >= Math.Max(1, options.Value.CircuitFailureThreshold))
            Trip(kind);
    }

    /// <summary>Opens the circuit now.</summary>
    public void Trip(LlmCircuitKind kind) =>
        Interlocked.Exchange(ref Of(kind).OpenUntilTicks,
            time.GetTimestamp() + (long)(options.Value.CircuitOpenSeconds * (double)time.TimestampFrequency));

    public void Reset(LlmCircuitKind kind)
    {
        var state = Of(kind);
        Interlocked.Exchange(ref state.Failures, 0);
        Interlocked.Exchange(ref state.OpenUntilTicks, 0);
    }
}

/// <summary>
/// OpenAI-compatible Chat Completions + Embeddings over a typed HttpClient. No SDK.
/// Privacy: request and response bodies are never logged (HttpClient loggers are removed in LlmSetup;
/// this class logs only status codes, model kinds and counts). The provider itself logs every request,
/// so callers send only synthetic/demo content (root CLAUDE.md rule 11).
/// </summary>
public sealed class OpenAiCompatibleClient(
    HttpClient http,
    IOptions<LlmOptions> options,
    IOptions<LlmRuntimeOptions> runtime,
    LlmCircuit circuit,
    ILogger<OpenAiCompatibleClient> logger) : ILlmClient
{
    private LlmOptions O => options.Value;
    private LlmRuntimeOptions R => runtime.Value;

    public bool IsAvailable => IsAvailableFor(LlmCircuitKind.Chat);

    public bool IsAvailableFor(LlmCircuitKind kind) => IsConfigured && !circuit.IsOpen(kind);

    private static LlmCircuitKind KindOf(LlmChatRequest request) =>
        request.Model == LlmModelKind.Vision ? LlmCircuitKind.Vision : LlmCircuitKind.Chat;

    private bool IsConfigured => !string.IsNullOrWhiteSpace(O.ApiKey) && !string.IsNullOrWhiteSpace(O.BaseUrl);

    public string EmbeddingModel => O.EmbeddingModel;

    public async Task<string> ChatAsync(LlmChatRequest request, CancellationToken ct)
    {
        var kind = KindOf(request);
        using var timeout = Timeout(ct, R.ChatTimeoutSeconds);
        using var response = await SendAsync("chat/completions", kind, () => ChatBody(request, stream: false),
            HttpCompletionOption.ResponseContentRead, ct, timeout.Token);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            var message = doc.RootElement.GetProperty("choices")[0].GetProperty("message");
            return message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String
                ? content.GetString() ?? ""
                : "";
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new LlmUnavailableException("LLM chat response has an unexpected shape.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            circuit.Fail(kind);
            throw new LlmUnavailableException("LLM chat timed out.");
        }
    }

    public async IAsyncEnumerable<string> StreamChatAsync(LlmChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var kind = KindOf(request);
        HttpResponseMessage sent;
        using (var firstByte = Timeout(ct, R.ChatTimeoutSeconds))
            sent = await SendAsync("chat/completions", kind, () => ChatBody(request, stream: true),
                HttpCompletionOption.ResponseHeadersRead, ct, firstByte.Token);
        using var response = sent;
        // Headers arrived: from here on the stream may take longer than the first-byte timeout,
        // but each read must make progress within it.
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(body, Encoding.UTF8);
        while (true)
        {
            string? line;
            using (var idle = Timeout(ct, R.ChatTimeoutSeconds))
            {
                try
                {
                    line = await reader.ReadLineAsync(idle.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    circuit.Fail(kind);
                    throw new LlmUnavailableException("LLM stream stalled.");
                }
                catch (IOException ex)
                {
                    circuit.Fail(kind);
                    throw new LlmUnavailableException("LLM stream broke.", inner: ex);
                }
            }
            if (line is null)
                yield break;
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;
            var data = line[5..].Trim();
            if (data == "[DONE]")
                yield break;
            var delta = ParseDelta(data);
            if (!string.IsNullOrEmpty(delta))
                yield return delta;
        }
    }

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken ct)
    {
        if (inputs.Count == 0)
            return [];
        using var timeout = Timeout(ct, R.EmbeddingTimeoutSeconds);
        using var response = await SendAsync("embeddings", LlmCircuitKind.Embedding, () => new JsonObject
        {
            ["model"] = O.EmbeddingModel,
            ["input"] = new JsonArray([.. inputs.Select(i => (JsonNode)JsonValue.Create(i))]),
        }, HttpCompletionOption.ResponseContentRead, ct, timeout.Token);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            var data = doc.RootElement.GetProperty("data");
            var result = new float[inputs.Count][];
            var position = 0;
            foreach (var item in data.EnumerateArray())
            {
                var index = item.TryGetProperty("index", out var i) && i.ValueKind == JsonValueKind.Number ? i.GetInt32() : position;
                var embedding = item.GetProperty("embedding");
                var vector = new float[embedding.GetArrayLength()];
                var k = 0;
                foreach (var v in embedding.EnumerateArray())
                    vector[k++] = v.GetSingle();
                result[index] = vector;
                position++;
            }
            if (result.Any(r => r is null))
                throw new LlmUnavailableException("LLM embeddings response is missing items.");
            return result;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("LLM embeddings response has an unexpected shape.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            circuit.Fail(LlmCircuitKind.Embedding);
            throw new LlmUnavailableException("LLM embeddings timed out.");
        }
    }

    /// <summary>Sends with exponential backoff on 429 only (max <see cref="LlmRuntimeOptions.MaxAttempts"/>).
    /// Any other failure counts against the circuit of <paramref name="kind"/> (except 4xx caused by our request)
    /// and throws at once.</summary>
    private async Task<HttpResponseMessage> SendAsync(string path, LlmCircuitKind kind, Func<JsonObject> body, HttpCompletionOption completion,
        CancellationToken callerCt, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new LlmUnavailableException("LLM is not configured.");
        if (circuit.IsOpen(kind))
            throw new LlmUnavailableException("LLM circuit is open after a recent outage.");

        var attempts = Math.Max(1, R.MaxAttempts);
        for (var attempt = 1; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, path)
                {
                    Content = new StringContent(body().ToJsonString(), Encoding.UTF8, "application/json"),
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", O.ApiKey);
                response = await http.SendAsync(request, completion, ct);
            }
            catch (OperationCanceledException) when (callerCt.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                circuit.Fail(kind);
                logger.LogWarning("LLM {Path} timed out", path);
                throw new LlmUnavailableException("LLM timed out.");
            }
            catch (HttpRequestException ex)
            {
                circuit.Fail(kind);
                logger.LogWarning("LLM {Path} unreachable ({Error})", path, ex.HttpRequestError);
                throw new LlmUnavailableException("LLM unreachable.", inner: ex);
            }

            if (response.IsSuccessStatusCode)
            {
                circuit.Reset(kind);
                return response;
            }

            var status = response.StatusCode;
            var retryAfter = response.Headers.RetryAfter?.Delta;
            response.Dispose();

            if (status == HttpStatusCode.TooManyRequests)
            {
                if (attempt >= attempts)
                {
                    logger.LogWarning("LLM {Path} rate limited after {Attempts} attempts", path, attempt);
                    throw new LlmUnavailableException("LLM rate limited.", rateLimited: true);
                }
                var delay = retryAfter is { } ra && ra > TimeSpan.Zero
                    ? TimeSpan.FromMilliseconds(Math.Min(ra.TotalMilliseconds, 10_000))
                    : TimeSpan.FromMilliseconds(R.BackoffBaseMs * Math.Pow(2, attempt - 1));
                logger.LogInformation("LLM {Path} returned 429; retry {Attempt} in {DelayMs} ms", path, attempt, (int)delay.TotalMilliseconds);
                try
                {
                    await Task.Delay(delay, ct);
                }
                catch (OperationCanceledException) when (!callerCt.IsCancellationRequested)
                {
                    throw new LlmUnavailableException("LLM rate limited.", rateLimited: true);
                }
                continue;
            }

            // 5xx = provider outage; 401/403 = bad key: both won't fix themselves within a request.
            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                circuit.Fail(kind, immediate: true);
            else if ((int)status >= 500)
                circuit.Fail(kind);
            logger.LogWarning("LLM {Path} returned {Status}", path, (int)status);
            throw new LlmUnavailableException($"LLM returned {(int)status}.");
        }
    }

    private JsonObject ChatBody(LlmChatRequest request, bool stream)
    {
        var messages = new JsonArray();
        foreach (var message in request.Messages)
        {
            JsonNode content;
            if (message.Parts.All(p => !p.IsImage))
            {
                content = string.Concat(message.Parts.Select(p => p.Text));
            }
            else
            {
                var parts = new JsonArray();
                foreach (var part in message.Parts)
                {
                    parts.Add(part.IsImage
                        ? new JsonObject
                        {
                            ["type"] = "image_url",
                            ["image_url"] = new JsonObject
                            {
                                ["url"] = $"data:{part.ImageMediaType};base64,{Convert.ToBase64String(part.Image.Span)}",
                            },
                        }
                        : new JsonObject { ["type"] = "text", ["text"] = part.Text ?? "" });
                }
                content = parts;
            }
            messages.Add(new JsonObject
            {
                ["role"] = message.Role switch { LlmRole.System => "system", LlmRole.Assistant => "assistant", _ => "user" },
                ["content"] = content,
            });
        }

        var body = new JsonObject
        {
            ["model"] = request.Model == LlmModelKind.Vision ? O.VisionModel : O.ChatModel,
            ["messages"] = messages,
            ["max_tokens"] = request.MaxTokens,
            ["temperature"] = request.Temperature,
            ["stream"] = stream,
        };
        if (request.JsonMode)
            body["response_format"] = new JsonObject { ["type"] = "json_object" };
        return body;
    }

    public static string? ParseDelta(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                return null;
            return choices[0].TryGetProperty("delta", out var delta)
                   && delta.TryGetProperty("content", out var content)
                   && content.ValueKind == JsonValueKind.String
                ? content.GetString()
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static CancellationTokenSource Timeout(CancellationToken ct, int seconds)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, seconds)));
        return cts;
    }
}
