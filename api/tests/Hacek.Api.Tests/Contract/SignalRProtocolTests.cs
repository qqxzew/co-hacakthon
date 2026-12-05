using System.Buffers;
using System.Text;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Tests.Contract;

/// <summary>
/// The SignalR JSON hub protocol configured with HacekJson keeps the contract shape. It serializes
/// results and event arguments by their runtime type, so unions returned directly (OpenChest) need care.
/// </summary>
public sealed class SignalRProtocolTests
{
    private static readonly JsonHubProtocol Protocol = CreateProtocol();

    private static JsonHubProtocol CreateProtocol()
    {
        var options = new JsonHubProtocolOptions();
        HacekJson.Apply(options.PayloadSerializerOptions);
        return new JsonHubProtocol(Options.Create(options));
    }

    private static JsonObject WriteFrame(HubMessage message)
    {
        var buffer = new ArrayBufferWriter<byte>();
        Protocol.WriteMessage(message, buffer);
        var text = Encoding.UTF8.GetString(buffer.WrittenSpan).TrimEnd('\u001e');
        return Assert.IsType<JsonObject>(JsonNode.Parse(text));
    }

    [Fact]
    public void Union_result_keeps_its_discriminator()
    {
        var frame = WriteFrame(CompletionMessage.WithResult("1", new ChestCoins(300)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"item":"coins","amount":300}"""), frame["result"]),
            frame.ToJsonString());
    }

    [Fact]
    public void Event_argument_keeps_the_contract_shape()
    {
        var probe = new Probe("p-c44", Iso.Parse("2026-12-05T09:22:50.000Z"), new GiftPayload("Mlzný Sumec", "Skin"));
        var frame = WriteFrame(new InvocationMessage(nameof(IPlayerClient.Probe), [probe]));
        var expected = JsonNode.Parse("""
            {"probeId":"p-c44","expiresAt":"2026-12-05T09:22:50.000Z","payload":{"kind":"gift","fromNick":"Mlzný Sumec","giftName":"Skin"}}
            """);
        Assert.True(JsonNode.DeepEquals(expected, frame["arguments"]![0]), frame.ToJsonString());
    }

    [Fact]
    public void Union_arguments_from_the_client_bind_by_parameter_type()
    {
        var input = new ReadOnlySequence<byte>(Encoding.UTF8.GetBytes(
            """{"type":1,"invocationId":"7","target":"Answer","arguments":["r3",{"zoneId":"z5","kind":"tap"}]}""" + "\u001e"));

        Assert.True(Protocol.TryParseMessage(ref input, new Binder(), out var message));
        var invocation = Assert.IsType<InvocationMessage>(message);
        Assert.Equal(["r3", new TapAnswer("z5")], invocation.Arguments);
    }

    private sealed class Binder : IInvocationBinder
    {
        public IReadOnlyList<Type> GetParameterTypes(string methodName) =>
            typeof(IPlayerHub).GetMethod(methodName)!.GetParameters().Select(p => p.ParameterType).ToArray();

        public Type GetReturnType(string invocationId) => typeof(object);

        public Type GetStreamItemType(string streamId) => typeof(object);
    }
}
