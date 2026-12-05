using System.Net;
using System.Text;
using System.Text.Json;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Llm;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Check;

public sealed class OpenAiCompatibleClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Bodies.Add(body);
            Requests.Add(request);
            return respond(request, body);
        }
    }

    private static (OpenAiCompatibleClient Client, LlmCircuit Circuit) Create(Handler handler, string apiKey = "k")
    {
        var options = Options.Create(new LlmOptions
        {
            BaseUrl = "https://llm.test/v1", ApiKey = apiKey, ChatModel = "chat-m", VisionModel = "vision-m", EmbeddingModel = "emb-m",
        });
        var runtime = Options.Create(new LlmRuntimeOptions { BackoffBaseMs = 0 });
        var circuit = new LlmCircuit(runtime, TimeProvider.System);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://llm.test/v1/") };
        return (new OpenAiCompatibleClient(http, options, runtime, circuit, NullLogger<OpenAiCompatibleClient>.Instance), circuit);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private const string ChatOk = """{"choices":[{"message":{"role":"assistant","content":"ahoj"}}]}""";

    [Fact]
    public async Task Retries_429_with_backoff_then_succeeds()
    {
        var calls = 0;
        var handler = new Handler((_, _) => ++calls < 3 ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) : Json(ChatOk));
        var (client, _) = Create(handler);

        var answer = await client.ChatAsync(new LlmChatRequest([LlmMessage.User("x")]), CancellationToken.None);

        Assert.Equal("ahoj", answer);
        Assert.Equal(3, calls);
        Assert.Equal("Bearer", handler.Requests[0].Headers.Authorization?.Scheme);
        Assert.EndsWith("/v1/chat/completions", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Gives_up_after_three_429s_as_rate_limited()
    {
        var handler = new Handler((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var (client, circuit) = Create(handler);

        var ex = await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(new LlmChatRequest([LlmMessage.User("x")]), CancellationToken.None));

        Assert.True(ex.RateLimited);
        Assert.Equal(3, handler.Requests.Count);
        Assert.False(circuit.IsOpen(LlmCircuitKind.Chat));
    }

    [Fact]
    public async Task Two_server_errors_open_only_that_kinds_circuit()
    {
        var handler = new Handler((_, _) => new HttpResponseMessage(HttpStatusCode.BadGateway));
        var (client, _) = Create(handler);
        var chat = new LlmChatRequest([LlmMessage.User("x")]);

        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(chat, CancellationToken.None));
        Assert.True(client.IsAvailable); // one failure (e.g. a single slow call) doesn't open it
        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(chat, CancellationToken.None));
        Assert.False(client.IsAvailable);
        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(chat, CancellationToken.None));
        Assert.Equal(2, handler.Requests.Count); // third call failed fast

        // Embeddings and vision have their own circuits.
        Assert.True(client.IsAvailableFor(LlmCircuitKind.Embedding));
        Assert.True(client.IsAvailableFor(LlmCircuitKind.Vision));
        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.EmbedAsync(["x"], CancellationToken.None));
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Bad_key_opens_the_circuit_at_once()
    {
        var handler = new Handler((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var (client, _) = Create(handler);

        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(new LlmChatRequest([LlmMessage.User("x")]), CancellationToken.None));
        Assert.False(client.IsAvailable);
    }

    [Theory]
    [InlineData("""{"choices": {"x": 1}}""")]
    [InlineData("""{"choices": [1]}""")]
    [InlineData("""[1, 2]""")]
    [InlineData("not json")]
    public void ParseDelta_tolerates_odd_shapes(string data) => Assert.Null(OpenAiCompatibleClient.ParseDelta(data));

    [Fact]
    public async Task Missing_api_key_is_unavailable_without_a_request()
    {
        var handler = new Handler((_, _) => Json(ChatOk));
        var (client, _) = Create(handler, apiKey: "");

        Assert.False(client.IsAvailable);
        await Assert.ThrowsAsync<LlmUnavailableException>(() => client.ChatAsync(new LlmChatRequest([LlmMessage.User("x")]), CancellationToken.None));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Vision_request_sends_image_as_data_url_and_json_mode()
    {
        var handler = new Handler((_, _) => Json(ChatOk));
        var (client, _) = Create(handler);

        await client.ChatAsync(new LlmChatRequest(
            [new LlmMessage(LlmRole.User, [LlmPart.FromText("přepiš"), LlmPart.FromImage(new byte[] { 1, 2, 3 }, "image/png")])],
            LlmModelKind.Vision, JsonMode: true), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Bodies[0]);
        var root = body.RootElement;
        Assert.Equal("vision-m", root.GetProperty("model").GetString());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        var parts = root.GetProperty("messages")[0].GetProperty("content");
        Assert.Equal("text", parts[0].GetProperty("type").GetString());
        Assert.Equal("data:image/png;base64,AQID", parts[1].GetProperty("image_url").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Embeddings_are_returned_in_input_order()
    {
        var handler = new Handler((_, _) => Json("""{"data":[{"index":1,"embedding":[0.5,0.5]},{"index":0,"embedding":[1,0]}]}"""));
        var (client, _) = Create(handler);

        var vectors = await client.EmbedAsync(["a", "b"], CancellationToken.None);

        Assert.Equal([1f, 0f], vectors[0]);
        Assert.Equal([0.5f, 0.5f], vectors[1]);
        Assert.Contains("\"model\":\"emb-m\"", handler.Bodies[0]);
    }

    [Fact]
    public async Task Streaming_parses_sse_deltas_until_done()
    {
        const string sse = """
            data: {"choices":[{"delta":{"role":"assistant"}}]}

            data: {"choices":[{"delta":{"content":"Ahoj "}}]}

            : keep-alive

            data: {"choices":[{"delta":{"content":"světe."}}]}

            data: [DONE]

            """;
        var handler = new Handler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(sse, Encoding.UTF8, "text/event-stream") });
        var (client, _) = Create(handler);

        var deltas = new List<string>();
        await foreach (var d in client.StreamChatAsync(new LlmChatRequest([LlmMessage.User("x")]), CancellationToken.None))
            deltas.Add(d);

        Assert.Equal(["Ahoj ", "světe."], deltas);
        Assert.Contains("\"stream\":true", handler.Bodies[0]);
    }
}
