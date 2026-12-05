// Owner: rooms-hub.

using System.Collections.Concurrent;
using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Infrastructure.Rooms;

/// <param name="PlayerId">Null for host connections.</param>
public sealed record ConnectionInfo(string Code, ConnectionRole Role, string? PlayerId);

/// <summary>connectionId → (room, role, player). Authoritative caller identity for the hub: written when the room
/// attaches a connection (synchronously on the room loop, before the Join/HostJoin reply, so the caller's next
/// call already resolves), cleared on DetachPlayer (kick), room close and disconnect. Thread-safe.
/// ConnectionIds are never logged.</summary>
public sealed class ConnectionMap
{
    /// <summary>How long a disconnected connection id stays known as gone (a late Join reply must not re-add it).</summary>
    public static readonly TimeSpan GoneFor = TimeSpan.FromMinutes(2);

    private readonly ConcurrentDictionary<string, ConnectionInfo> _items = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _gone = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _kicked = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;

    public ConnectionMap()
        : this(TimeProvider.System)
    {
    }

    public ConnectionMap(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    public int Count => _items.Count;

    /// <summary>Known-gone ids (tests).</summary>
    public int GoneCount => _gone.Count;

    public void Set(string connectionId, ConnectionInfo info)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionId);
        ArgumentNullException.ThrowIfNull(info);
        _items[connectionId] = info;
    }

    /// <summary>Records the connection unless it already disconnected (a Join that was still queued in the room
    /// when the socket dropped). False = gone: the caller must not add it to any group.</summary>
    public bool TrySet(string connectionId, ConnectionInfo info)
    {
        if (IsGone(connectionId))
            return false;
        Set(connectionId, info);
        // OnDisconnectedAsync may have run between the check and the write: it marks gone before it removes.
        if (!IsGone(connectionId))
            return true;
        _items.TryRemove(KeyValuePair.Create(connectionId, info));
        return false;
    }

    /// <summary>Hub OnDisconnectedAsync, before <see cref="Remove"/>: later TrySet calls for the id fail.</summary>
    public void MarkGone(string connectionId)
    {
        if (connectionId is null)
            return;
        var now = _time.GetTimestamp();
        _gone[connectionId] = now;
        foreach (var (id, at) in _gone)
        {
            if (_time.GetElapsedTime(at, now) > GoneFor)
                _gone.TryRemove(KeyValuePair.Create(id, at));
        }
    }

    public bool IsGone(string connectionId) =>
        connectionId is not null && _gone.TryGetValue(connectionId, out var at) && _time.GetElapsedTime(at) <= GoneFor;

    /// <summary>The connection was removed by a kick: a Join from it is rejected as 'kicked' (a fresh session on the
    /// same socket would otherwise be back within a second). Forgotten on disconnect.</summary>
    public void MarkKicked(string connectionId)
    {
        if (connectionId is not null)
            _kicked[connectionId] = 0;
    }

    public bool IsKicked(string connectionId) => connectionId is not null && _kicked.ContainsKey(connectionId);

    /// <summary>Disconnect: the kicked marker of the connection is no longer needed.</summary>
    public void ForgetKicked(string connectionId)
    {
        if (connectionId is not null)
            _kicked.TryRemove(connectionId, out _);
    }

    public ConnectionInfo? Get(string connectionId) =>
        connectionId is not null && _items.TryGetValue(connectionId, out var info) ? info : null;

    public void Remove(string connectionId)
    {
        if (connectionId is not null)
            _items.TryRemove(connectionId, out _);
    }

    /// <summary>Every connection of the room (snapshot).</summary>
    public IReadOnlyList<KeyValuePair<string, ConnectionInfo>> ForRoom(string code) =>
        [.. _items.Where(kv => kv.Value.Code == code)];

    /// <summary>Removes one connection if it belongs to the player in the room.</summary>
    public bool RemovePlayerConnection(string code, string playerId, string connectionId) =>
        _items.TryGetValue(connectionId, out var info)
        && info.Code == code && info.Role == ConnectionRole.Player && info.PlayerId == playerId
        && _items.TryRemove(KeyValuePair.Create(connectionId, info));

    /// <summary>Removes and returns every connection of the player.</summary>
    public IReadOnlyList<string> RemovePlayer(string code, string playerId)
    {
        var removed = new List<string>();
        foreach (var (connectionId, info) in _items)
        {
            if (info.Code == code && info.Role == ConnectionRole.Player && info.PlayerId == playerId
                && _items.TryRemove(KeyValuePair.Create(connectionId, info)))
                removed.Add(connectionId);
        }
        return removed;
    }

    /// <summary>Removes every connection of the room and returns them.</summary>
    public IReadOnlyList<KeyValuePair<string, ConnectionInfo>> RemoveRoom(string code)
    {
        var removed = new List<KeyValuePair<string, ConnectionInfo>>();
        foreach (var entry in _items)
        {
            if (entry.Value.Code == code && _items.TryRemove(entry))
                removed.Add(entry);
        }
        return removed;
    }
}
