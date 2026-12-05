// Owner: rooms-hub.

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Hacek.Api.Features.Game;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// The JSON hub protocol (HacekJson options) with one change: a failed invocation's error is exactly the
/// <see cref="HubErrorCode"/> wire name (realtime.ts "Errors"). SignalR's dispatcher always wraps exceptions as
/// "An unexpected error occurred invoking 'X' on the server. HubException: roomNotFound"; this strips the wrapper,
/// and every other error (binding failures, unexpected exceptions) becomes exactly 'invalid', so no server detail
/// ever reaches a client. Registered under the name "json", replacing the default JSON protocol. Also reports written
/// completions to <see cref="AfterAck"/> (resync after the Join/HostJoin ack).
/// </summary>
public sealed class HubErrorProtocol : IHubProtocol
{
    private const string Marker = nameof(HubException) + ": ";

    private static readonly HashSet<string> WireCodes =
        [.. Enum.GetValues<HubErrorCode>().Select(c => c.WireName())];

    private readonly JsonHubProtocol _inner;

    public HubErrorProtocol(IOptions<JsonHubProtocolOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _inner = new JsonHubProtocol(options);
    }

    public string Name => _inner.Name;

    public int Version => _inner.Version;

    public TransferFormat TransferFormat => _inner.TransferFormat;

    public bool IsVersionSupported(int version) => _inner.IsVersionSupported(version);

    public bool TryParseMessage(ref ReadOnlySequence<byte> input, IInvocationBinder binder, [NotNullWhen(true)] out HubMessage? message) =>
        _inner.TryParseMessage(ref input, binder, out message);

    public void WriteMessage(HubMessage message, IBufferWriter<byte> output)
    {
        _inner.WriteMessage(Rewrite(message), output);
        // Under the connection's write lock: whatever the hook triggers is written after this completion.
        if (message is CompletionMessage { HasResult: true } completion)
            AfterAck.Written(completion.Result);
    }

    public ReadOnlyMemory<byte> GetMessageBytes(HubMessage message) => _inner.GetMessageBytes(Rewrite(message));

    /// <summary>The wire code inside a dispatcher error message; anything unrecognised → 'invalid'.</summary>
    public static string CodeOf(string error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (WireCodes.Contains(error))
            return error;
        var at = error.LastIndexOf(Marker, StringComparison.Ordinal);
        if (at >= 0)
        {
            var code = error[(at + Marker.Length)..];
            if (WireCodes.Contains(code))
                return code;
        }
        return HubErrorCode.Invalid.WireName();
    }

    private static HubMessage Rewrite(HubMessage message)
    {
        if (message is not CompletionMessage { Error: { } error, InvocationId: { } invocationId } completion)
            return message;
        var code = CodeOf(error);
        if (code == error)
            return message;
        return new CompletionMessage(invocationId, code, result: null, hasResult: false) { Headers = completion.Headers };
    }
}

public static class HubErrorProtocolSetup
{
    /// <summary>Call after AddHacekRealtime(): replaces the "json" hub protocol with <see cref="HubErrorProtocol"/>
    /// (same HacekJson options; other protocols are kept).</summary>
    public static IServiceCollection AddHacekHubErrors(this IServiceCollection services)
    {
        for (var i = services.Count - 1; i >= 0; i--)
        {
            if (services[i].ServiceType == typeof(IHubProtocol) && services[i].ImplementationType == typeof(JsonHubProtocol))
                services.RemoveAt(i);
        }
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHubProtocol, HubErrorProtocol>());
        return services;
    }
}
