// Owner: rooms-hub. The ASP.NET side of Domain/IRoomOutput.

using System.Threading.Channels;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.SignalR;
using ConnectionInfo = Hacek.Api.Infrastructure.Rooms.ConnectionInfo;

namespace Hacek.Api.Features.Game;

/// <summary>Per room: an ordered outbound queue (Channel) drained by one pump that awaits
/// IHubContext&lt;GameHub&gt;.Clients.Group/Client(...).SendAsync(event.Name, event.Payload) and
/// Groups.Add/RemoveFromGroupAsync in emit order. Send failures are logged (room code + event name only).</summary>
public sealed class SignalRRoomOutputFactory : IRoomOutputFactory
{
    private readonly IHubContext<GameHub> _hub;
    private readonly ConnectionMap _connections;
    private readonly ILogger<SignalRRoomOutputFactory> _logger;

    public SignalRRoomOutputFactory(IHubContext<GameHub> hub, ConnectionMap connections, ILogger<SignalRRoomOutputFactory> logger)
    {
        ArgumentNullException.ThrowIfNull(hub);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(logger);
        _hub = hub;
        _connections = connections;
        _logger = logger;
    }

    public IRoomOutput For(string code) => new SignalRRoomOutput(code, _hub, _connections, _logger);
}

/// <summary>
/// One room's outbound side. Every <see cref="IRoomOutput"/> method returns at once: the work is queued and a single
/// pump runs it in order, so the room loop never awaits the network and each connection sees events in emit order.
/// The connection map is updated synchronously (Attach* before the Join/HostJoin reply, Detach before later calls
/// are handled); the matching group changes are queued in order with the events, so every event emitted after
/// Attach* reaches the new connection and the Kicked event still reaches a kicked player before its removal.
/// </summary>
public sealed class SignalRRoomOutput : IRoomOutput
{
    /// <summary>A slow client must not stall the room's pump forever.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);

    private readonly Channel<Work> _queue = Channel.CreateUnbounded<Work>(new UnboundedChannelOptions { SingleReader = true });
    private readonly string _code;
    private readonly IHubContext<GameHub> _hub;
    private readonly ConnectionMap _connections;
    private readonly ILogger _logger;

    public SignalRRoomOutput(string code, IHubContext<GameHub> hub, ConnectionMap connections, ILogger logger)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentNullException.ThrowIfNull(hub);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(logger);
        _code = code;
        _hub = hub;
        _connections = connections;
        _logger = logger;
        Completion = Task.Run(PumpAsync);
    }

    /// <summary>Completes when the pump has drained everything queued before <see cref="Close"/>.</summary>
    public Task Completion { get; }

    public void ToHost(HostEvent e) => Send(HubGroups.Host(_code), group: true, e.Name, e.Payload);

    public void ToAllPlayers(PlayerEvent e) => Send(HubGroups.Players(_code), group: true, e.Name, e.Payload);

    public void ToPlayer(string playerId, PlayerEvent e) => Send(HubGroups.Player(_code, playerId), group: true, e.Name, e.Payload);

    public void ToHostConnection(string connectionId, HostEvent e) => Send(connectionId, group: false, e.Name, e.Payload);

    public void ToPlayerConnection(string connectionId, PlayerEvent e) => Send(connectionId, group: false, e.Name, e.Payload);

    public void AttachHost(string connectionId)
    {
        // A connection that dropped while its HostJoin was queued is not re-added (stale map entry, dead group member).
        if (!_connections.TrySet(connectionId, new ConnectionInfo(_code, ConnectionRole.Host, null)))
            return;
        var group = HubGroups.Host(_code);
        Enqueue("AttachHost", ct => _hub.Groups.AddToGroupAsync(connectionId, group, ct));
    }

    public void AttachPlayer(string connectionId, string playerId)
    {
        if (!_connections.TrySet(connectionId, new ConnectionInfo(_code, ConnectionRole.Player, playerId)))
            return;
        var players = HubGroups.Players(_code);
        var own = HubGroups.Player(_code, playerId);
        Enqueue("AttachPlayer", async ct =>
        {
            await _hub.Groups.AddToGroupAsync(connectionId, players, ct).ConfigureAwait(false);
            await _hub.Groups.AddToGroupAsync(connectionId, own, ct).ConfigureAwait(false);
        });
    }

    public void DetachPlayer(string playerId)
    {
        var removed = _connections.RemovePlayer(_code, playerId);
        foreach (var connectionId in removed)
            _connections.MarkKicked(connectionId);
        if (removed.Count == 0)
            return;
        var players = HubGroups.Players(_code);
        var own = HubGroups.Player(_code, playerId);
        Enqueue("DetachPlayer", async ct =>
        {
            foreach (var connectionId in removed)
            {
                await _hub.Groups.RemoveFromGroupAsync(connectionId, players, ct).ConfigureAwait(false);
                await _hub.Groups.RemoveFromGroupAsync(connectionId, own, ct).ConfigureAwait(false);
            }
        });
    }

    public void DetachConnection(string connectionId, string playerId)
    {
        if (!_connections.RemovePlayerConnection(_code, playerId, connectionId))
            return;
        var players = HubGroups.Players(_code);
        var own = HubGroups.Player(_code, playerId);
        Enqueue("DetachConnection", async ct =>
        {
            await _hub.Groups.RemoveFromGroupAsync(connectionId, players, ct).ConfigureAwait(false);
            await _hub.Groups.RemoveFromGroupAsync(connectionId, own, ct).ConfigureAwait(false);
        });
    }

    public void Close()
    {
        // Runs after everything queued so far (final PhaseChanged etc.), then the pump stops.
        Enqueue("Close", async ct =>
        {
            foreach (var (connectionId, info) in _connections.RemoveRoom(_code))
            {
                if (info.Role == ConnectionRole.Host)
                {
                    await _hub.Groups.RemoveFromGroupAsync(connectionId, HubGroups.Host(_code), ct).ConfigureAwait(false);
                }
                else
                {
                    await _hub.Groups.RemoveFromGroupAsync(connectionId, HubGroups.Players(_code), ct).ConfigureAwait(false);
                    if (info.PlayerId is { } playerId)
                        await _hub.Groups.RemoveFromGroupAsync(connectionId, HubGroups.Player(_code, playerId), ct).ConfigureAwait(false);
                }
            }
        });
        _queue.Writer.TryComplete();
    }

    private void Send(string target, bool group, string name, object? payload)
    {
        // Events without a payload (ShopClosed, Kicked) are invocations with no arguments.
        object?[] args = payload is null ? [] : [payload];
        Enqueue(name, ct =>
        {
            var proxy = group ? _hub.Clients.Group(target) : _hub.Clients.Client(target);
            return proxy.SendCoreAsync(name, args, ct);
        });
    }

    /// <summary>After Close the queue is completed: later work is dropped (the room is gone).</summary>
    private void Enqueue(string label, Func<CancellationToken, Task> run) => _queue.Writer.TryWrite(new Work(label, run));

    private async Task PumpAsync()
    {
        await foreach (var work in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                using var timeout = new CancellationTokenSource(SendTimeout);
                await work.Run(timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Room code + event name only: never connection ids, payloads or exception messages.
                _logger.LogWarning("Room {Code}: {Event} not delivered ({ErrorType})", _code, work.Label, ex.GetType().Name);
            }
        }
    }

    private readonly record struct Work(string Label, Func<CancellationToken, Task> Run);
}
