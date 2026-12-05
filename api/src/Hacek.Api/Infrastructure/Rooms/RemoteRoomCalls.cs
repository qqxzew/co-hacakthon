// Owner: rooms-hub (multi-replica). ARCHITECTURE.md "Multi-replica".

using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// The owner side of the command bus. A forwarded hub call runs the real <see cref="GameHub"/> method here, on the
/// replica that owns the room, with a stand-in caller context for the remote connection: same validation, same
/// <see cref="ConnectionMap"/> identity rules (the owner's map is authoritative for every connection of its rooms),
/// same error mapping. The remote connection's Context.Items live here between calls and are dropped on its
/// disconnect. Group membership and events reach the remote connection through the SignalR Redis backplane.
/// Join/HostJoin replies are held until the caller's replica reports them written (<see cref="HubCallCodec.Ack"/>),
/// so the resync still follows the reply on the wire (<see cref="AfterAck"/> fallback: 2 s).
/// Logs carry room codes, method names and error types only.
/// </summary>
public sealed class RemoteRoomCalls : IRemoteRoomHandler
{
    /// <summary>Context.Items marker of a forwarded call: GameHub never forwards it again.</summary>
    public const string ForwardedKey = "hacek.forwarded";

    /// <summary>Remote connections with no call for this long are forgotten (their replica died silently).</summary>
    public static readonly TimeSpan IdleConnection = TimeSpan.FromHours(3);

    private static readonly TimeSpan AckHold = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, RemoteConnection> _remote = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (object Result, long At)> _acks = new(StringComparer.Ordinal);
    private readonly IServiceProvider _services;
    private readonly RoomRegistry _registry;
    private readonly ConnectionMap _connections;
    private readonly IRoomLease _lease;
    private readonly TimeProvider _time;
    private readonly ILogger<RemoteRoomCalls> _logger;

    public RemoteRoomCalls(IServiceProvider services, RoomRegistry registry, ConnectionMap connections, IRoomLease lease,
        ILogger<RemoteRoomCalls> logger, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(logger);
        _services = services;
        _registry = registry;
        _connections = connections;
        _lease = lease;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Remote connections this replica knows (tests, diagnostics).</summary>
    public int RemoteConnectionCount => _remote.Count;

    public async Task<RemoteReply> HandleAsync(string code, string callId, RemoteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var reply = request.Kind switch
            {
                RemoteKind.Hub => await HubAsync(code, callId, request, ct).ConfigureAwait(false),
                RemoteKind.Post => await PostAsync(callId, request).ConfigureAwait(false),
                RemoteKind.Query => await QueryAsync(code, request, ct).ConfigureAwait(false),
                _ => RemoteReply.Failed(HubErrorCode.Invalid.WireName()),
            };
            // Shutting down: a call that found the room already handed off (removed, not closed) must not tell the
            // client 'roomEnded' (terminal). NotOwned makes the sender retry against the next owner.
            if (reply is { Status: RemoteStatus.Error } && reply.Error == HubErrorCode.RoomEnded.WireName()
                && _registry.IsStopping && !_registry.IsEnded(code))
                return RemoteReply.NotOwned;
            return reply;
        }
        catch (JsonException)
        {
            return RemoteReply.Failed(HubErrorCode.Invalid.WireName());
        }
    }

    /// <summary>This replica runs the room, closed it (tombstone), or holds its lease (restoring, frozen report).</summary>
    private bool Owns(string code) => _registry.TryGet(code) is not null || _registry.IsEnded(code) || _lease.Holds(code);

    private async Task<RemoteReply> HubAsync(string code, string callId, RemoteRequest request, CancellationToken ct)
    {
        if (!Owns(code))
            return RemoteReply.NotOwned;
        var method = HubCallCodec.Find(request.Method);
        if (method is null || request.ConnectionId is not { Length: > 0 } connectionId)
            return RemoteReply.Failed(HubErrorCode.Invalid.WireName());

        var joins = method.Name is nameof(GameHub.Join) or nameof(GameHub.HostJoin);
        RemoteConnection? remote;
        if (joins)
        {
            Prune();
            remote = _remote.GetOrAdd(connectionId, _ => new RemoteConnection());
        }
        else if (!_remote.TryGetValue(connectionId, out remote))
        {
            return RemoteReply.Unknown;
        }
        remote.Touch(_time);

        var args = HubCallCodec.Bind(method, request.Args);
        try
        {
            var (result, json) = await InvokeAsync(method, connectionId, remote, args, ct).ConfigureAwait(false);
            if (joins && result is not null)
                _acks[callId] = (result, _time.GetTimestamp());
            return RemoteReply.Ok(json);
        }
        catch (HubException ex)
        {
            return RemoteReply.Failed(HubErrorProtocol.CodeOf(ex.Message ?? ""));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogWarning("Room {Code}: forwarded {Method} failed ({ErrorType})", code, method.Name, ex.GetType().Name);
            return RemoteReply.Failed(HubErrorCode.Invalid.WireName());
        }
    }

    private async Task<RemoteReply> PostAsync(string callId, RemoteRequest request)
    {
        var connectionId = request.ConnectionId;
        switch (request.Method)
        {
            case HubCallCodec.Ack:
                // The acked call's id travels as the argument (the post has its own call id).
                var acked = HubCallCodec.ReadString(request.Args, 0) ?? callId;
                if (_acks.TryRemove(acked, out var held))
                    AfterAck.Written(held.Result);
                return RemoteReply.Ok(null);

            case HubCallCodec.Disconnected when connectionId is not null:
                // Gone first: a Join of this connection still queued in a room must not attach it afterwards.
                _connections.MarkGone(connectionId);
                if (_remote.TryRemove(connectionId, out var gone))
                {
                    await RunAsync(connectionId, gone, CancellationToken.None,
                        hub => hub.OnDisconnectedAsync(null)).ConfigureAwait(false);
                }
                return RemoteReply.Ok(null);

            case nameof(GameHub.React) when connectionId is not null && _remote.TryGetValue(connectionId, out var reacting):
                var method = HubCallCodec.Find(nameof(GameHub.React))!;
                reacting.Touch(_time);
                await InvokeAsync(method, connectionId, reacting, HubCallCodec.Bind(method, request.Args), CancellationToken.None)
                    .ConfigureAwait(false);
                return RemoteReply.Ok(null);

            default:
                return RemoteReply.Ok(null);
        }
    }

    private async Task<RemoteReply> QueryAsync(string code, RemoteRequest request, CancellationToken ct)
    {
        if (!Owns(code))
            return RemoteReply.NotOwned;
        try
        {
            switch (request.Method)
            {
                case HubCallCodec.RoomInfoQuery:
                {
                    var room = await _registry.GetOrRestoreAsync(code, ct).ConfigureAwait(false);
                    if (room is null)
                        return RemoteReply.Failed(HubErrorCode.RoomEnded.WireName());
                    var info = await room.SendAsync(new GetRoomInfoCmd(), ct).ConfigureAwait(false);
                    return RemoteReply.Ok(JsonSerializer.SerializeToElement(info, HacekJson.Options));
                }
                case HubCallCodec.ReportQuery:
                {
                    var token = HubCallCodec.ReadString(request.Args, 0) ?? "";
                    if (_registry.GetFrozenReport(code, token, out var tokenOk) is { } frozen)
                    {
                        return tokenOk
                            ? RemoteReply.Ok(JsonSerializer.SerializeToElement(frozen, HacekJson.Options))
                            : RemoteReply.Failed(HubErrorCode.BadToken.WireName());
                    }
                    var room = await _registry.GetOrRestoreAsync(code, ct).ConfigureAwait(false);
                    if (room is null)
                        return RemoteReply.Failed(HubErrorCode.RoomEnded.WireName());
                    var report = await room.SendAsync(new GetReportCmd(token), ct).ConfigureAwait(false);
                    return RemoteReply.Ok(JsonSerializer.SerializeToElement(report, HacekJson.Options));
                }
                default:
                    return RemoteReply.Failed(HubErrorCode.Invalid.WireName());
            }
        }
        catch (GameException ex)
        {
            return RemoteReply.Failed(ex.Code.WireName());
        }
    }

    private async Task<(object? Result, JsonElement? Json)> InvokeAsync(MethodInfo method, string connectionId, RemoteConnection remote,
        object?[] args, CancellationToken ct)
    {
        object? result = null;
        JsonElement? json = null;
        await RunAsync(connectionId, remote, ct, async hub =>
        {
            var task = (Task)method.Invoke(hub, BindingFlags.DoNotWrapExceptions, binder: null, args, culture: null)!;
            await task.ConfigureAwait(false);
            result = HubCallCodec.ResultObject(method, task);
            json = HubCallCodec.Encode(method, result);
        }).ConfigureAwait(false);
        return (result, json);
    }

    private async Task RunAsync(string connectionId, RemoteConnection remote, CancellationToken ct, Func<GameHub, Task> call)
    {
        var hub = ActivatorUtilities.CreateInstance<GameHub>(_services);
        try
        {
            hub.Context = new ForwardedCallerContext(connectionId, remote.Items, ct);
            await call(hub).ConfigureAwait(false);
        }
        finally
        {
            hub.Dispose();
        }
    }

    private void Prune()
    {
        var now = _time.GetTimestamp();
        foreach (var (callId, held) in _acks)
        {
            if (_time.GetElapsedTime(held.At, now) > AckHold)
                _acks.TryRemove(KeyValuePair.Create(callId, held));
        }
        foreach (var (connectionId, remote) in _remote)
        {
            if (_time.GetElapsedTime(remote.LastSeen, now) > IdleConnection)
                _remote.TryRemove(KeyValuePair.Create(connectionId, remote));
        }
    }

    private sealed class RemoteConnection
    {
        public RemoteConnection()
        {
            Items[ForwardedKey] = true;
        }

        public ConcurrentDictionary<object, object?> Items { get; } = new();

        public long LastSeen { get; private set; }

        public void Touch(TimeProvider time) => LastSeen = time.GetTimestamp();
    }
}

/// <summary>The caller context of a forwarded hub call: the remote connection's id and its Items (kept by the owner).
/// Abort is a no-op here (the connection lives on another replica).</summary>
internal sealed class ForwardedCallerContext(string connectionId, IDictionary<object, object?> items, CancellationToken aborted)
    : HubCallerContext
{
    public override string ConnectionId => connectionId;

    public override string? UserIdentifier => null;

    public override ClaimsPrincipal? User => null;

    public override IDictionary<object, object?> Items => items;

    public override IFeatureCollection Features { get; } = new FeatureCollection();

    public override CancellationToken ConnectionAborted => aborted;

    public override void Abort()
    {
    }
}
