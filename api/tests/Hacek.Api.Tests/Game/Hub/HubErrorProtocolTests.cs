using System.Buffers;
using System.Text;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Game.Hub;

public sealed class HubErrorProtocolTests
{
    private static readonly HubErrorProtocol Protocol = Create();

    private static HubErrorProtocol Create()
    {
        var options = new JsonHubProtocolOptions();
        HacekJson.Apply(options.PayloadSerializerOptions);
        return new HubErrorProtocol(Options.Create(options));
    }

    private static JsonObject Write(HubMessage message)
    {
        var buffer = new ArrayBufferWriter<byte>();
        Protocol.WriteMessage(message, buffer);
        return (JsonObject)JsonNode.Parse(Encoding.UTF8.GetString(buffer.WrittenSpan).TrimEnd('\u001e'))!;
    }

    [Theory]
    [InlineData("An unexpected error occurred invoking 'Join' on the server. HubException: roomNotFound", "roomNotFound")]
    [InlineData("An unexpected error occurred invoking 'Answer' on the server. HubException: alreadyAnswered", "alreadyAnswered")]
    [InlineData("kicked", "kicked")]
    [InlineData("An unexpected error occurred invoking 'Join' on the server.", "invalid")]
    [InlineData("Failed to invoke 'Answer' due to an error on the server. InvalidDataException: Error binding arguments.", "invalid")]
    [InlineData("An unexpected error occurred invoking 'Join' on the server. HubException: something else", "invalid")]
    public void Errors_on_the_wire_are_exactly_a_code(string error, string expected) =>
        Assert.Equal(expected, HubErrorProtocol.CodeOf(error));

    [Fact]
    public void An_after_ack_action_runs_once_when_that_result_is_written()
    {
        var result = new AnswerAck(false);
        var other = new AnswerAck(false); // equal record, different instance: must not trigger
        var runs = 0;
        AfterAck.Run(result, () => Interlocked.Increment(ref runs));

        Write(CompletionMessage.WithResult("1", other));
        Assert.Equal(0, runs);
        Write(CompletionMessage.WithResult("2", result));
        Assert.Equal(1, runs);
        Write(CompletionMessage.WithResult("3", result));
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task An_after_ack_action_still_runs_when_the_result_is_never_written()
    {
        var ran = new TaskCompletionSource();
        AfterAck.Run(new AnswerAck(true), () => ran.TrySetResult());
        await ran.Task.WaitAsync(AfterAck.Fallback + TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Completion_errors_are_rewritten_and_results_untouched()
    {
        var failed = Write(CompletionMessage.WithError("7", "An unexpected error occurred invoking 'Join' on the server. HubException: kicked"));
        Assert.Equal("kicked", failed["error"]!.GetValue<string>());
        Assert.Equal("7", failed["invocationId"]!.GetValue<string>());

        var ok = Write(CompletionMessage.WithResult("8", new AnswerAck(true)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"final":true}"""), ok["result"]));

        var bytes = Protocol.GetMessageBytes(CompletionMessage.WithError("9", "boom"));
        Assert.Contains("\"error\":\"invalid\"", Encoding.UTF8.GetString(bytes.Span), StringComparison.Ordinal);
    }

    [Fact]
    public void Is_the_json_protocol()
    {
        Assert.Equal("json", Protocol.Name);
        Assert.True(Protocol.IsVersionSupported(1));
    }
}
