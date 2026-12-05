using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Tests.Infrastructure;

/// <summary>Records everything a room emits, in order. Also its own factory (one recorder for every room).</summary>
public sealed class RecordingRoomOutput : IRoomOutput, IRoomOutputFactory
{
    public enum Target { Host, AllPlayers, Player, HostConnection, PlayerConnection, AttachHost, AttachPlayer, DetachPlayer, DetachConnection, Close }

    /// <param name="Key">playerId (Player, AttachPlayer, DetachPlayer) or connectionId (…Connection, Attach*).</param>
    public sealed record Sent(Target Target, string? Key, string? Name, object? Payload, string? PlayerId = null);

    private readonly Lock _gate = new();
    private readonly List<Sent> _log = [];
    private readonly Dictionary<string, string> _connectionPlayer = [];

    public IRoomOutput For(string code) => this;

    public IReadOnlyList<Sent> Log
    {
        get
        {
            lock (_gate)
                return [.. _log];
        }
    }

    public void Clear()
    {
        lock (_gate)
            _log.Clear();
    }

    /// <summary>Host-side events (group + host connections), in order.</summary>
    public IReadOnlyList<Sent> HostEvents() =>
        [.. Log.Where(s => s.Target is Target.Host or Target.HostConnection)];

    /// <summary>Everything the given player receives (players group, own group, own connections), in order.</summary>
    public IReadOnlyList<Sent> PlayerEvents(string playerId) =>
        [.. Log.Where(s => s.Target == Target.AllPlayers
                           || (s.Target == Target.Player && s.Key == playerId)
                           || (s.Target == Target.PlayerConnection && s.PlayerId == playerId))];

    public IReadOnlyList<T> Payloads<T>(IEnumerable<Sent> events) => [.. events.Select(e => e.Payload).OfType<T>()];

    public void ToHost(HostEvent e) => Add(new(Target.Host, null, e.Name, e.Payload));
    public void ToAllPlayers(PlayerEvent e) => Add(new(Target.AllPlayers, null, e.Name, e.Payload));
    public void ToPlayer(string playerId, PlayerEvent e) => Add(new(Target.Player, playerId, e.Name, e.Payload, playerId));
    public void ToHostConnection(string connectionId, HostEvent e) => Add(new(Target.HostConnection, connectionId, e.Name, e.Payload));

    public void ToPlayerConnection(string connectionId, PlayerEvent e)
    {
        string? playerId;
        lock (_gate)
            _connectionPlayer.TryGetValue(connectionId, out playerId);
        Add(new(Target.PlayerConnection, connectionId, e.Name, e.Payload, playerId));
    }

    public void AttachHost(string connectionId) => Add(new(Target.AttachHost, connectionId, null, null));

    public void AttachPlayer(string connectionId, string playerId)
    {
        lock (_gate)
            _connectionPlayer[connectionId] = playerId;
        Add(new(Target.AttachPlayer, connectionId, null, null, playerId));
    }

    public void DetachPlayer(string playerId) => Add(new(Target.DetachPlayer, playerId, null, null, playerId));

    public void DetachConnection(string connectionId, string playerId) =>
        Add(new(Target.DetachConnection, connectionId, null, null, playerId));

    public void Close() => Add(new(Target.Close, null, null, null));

    private void Add(Sent sent)
    {
        lock (_gate)
            _log.Add(sent);
    }
}
