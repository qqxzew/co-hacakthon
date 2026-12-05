// Interfaces the pure domain needs from the outside world. Implementations live outside Domain/:
// IRoomOutput → Features/Game/SignalRRoomOutput.cs (rooms-hub), tests → RecordingRoomOutput;
// ISnapshotStore → Infrastructure/Rooms/SnapshotStore.cs (rooms-hub);
// ITimerFactory → SystemTimerFactory (here), tests → FakeTimerFactory;
// IRoomLifetime → Infrastructure/Rooms/RoomRegistry.cs (rooms-hub).

namespace Hacek.Api.Features.Game.Domain;

/// <summary>
/// Outgoing events of one room, bound to its code. Every method is NON-BLOCKING and ORDER-PRESERVING:
/// the implementation enqueues to a per-room outbound queue that a single pump drains in order, so the actor
/// never awaits the network and a connection sees events in the order the room emitted them (resync order).
/// Groups (Infrastructure/Realtime/HubGroups): room:{code}:host, room:{code}:players, player:{code}:{playerId}.
/// </summary>
public interface IRoomOutput
{
    /// <summary>Group room:{code}:host (every host connection).</summary>
    void ToHost(HostEvent e);

    /// <summary>Group room:{code}:players.</summary>
    void ToAllPlayers(PlayerEvent e);

    /// <summary>Group player:{code}:{playerId} (all connections of that player).</summary>
    void ToPlayer(string playerId, PlayerEvent e);

    /// <summary>One connection (resync after HostJoin).</summary>
    void ToHostConnection(string connectionId, HostEvent e);

    /// <summary>One connection (resync after Join).</summary>
    void ToPlayerConnection(string connectionId, PlayerEvent e);

    /// <summary>Adds the connection to room:{code}:host and records it in the connection map. Queued in order:
    /// events emitted after this call reach the connection.</summary>
    void AttachHost(string connectionId);

    /// <summary>Adds the connection to room:{code}:players and player:{code}:{playerId}; records it.</summary>
    void AttachPlayer(string connectionId, string playerId);

    /// <summary>After Kicked: removes every connection of the player from the room groups and the connection
    /// map, so its later hub calls fail as 'invalid' (and a Join from them as 'kicked').</summary>
    void DetachPlayer(string playerId);

    /// <summary>One connection of the player leaves the room groups and the connection map (a player over the
    /// per-player connection cap loses its oldest connection). Its later hub calls fail as 'invalid'.</summary>
    void DetachConnection(string connectionId, string playerId);

    /// <summary>Room disposed: flush what is queued, then stop the pump and forget the room's connections.</summary>
    void Close();
}

public interface IRoomOutputFactory
{
    IRoomOutput For(string code);
}

/// <summary>Room snapshots (Redis room:{code}:state; in-memory for tests or while Redis is down).
/// Implementations never throw for connectivity problems: they log (code only) and degrade.</summary>
public interface ISnapshotStore
{
    /// <param name="json">RoomStateJson.Serialize output.</param>
    /// <param name="expiresAt">Absolute key expiry (RoomState.ExpiresAt): the TTL never extends past 3 h.</param>
    Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct);

    Task<byte[]?> LoadAsync(string code, CancellationToken ct);

    /// <summary>Used by code generation to avoid collisions with rooms owned by other replicas.</summary>
    Task<bool> ExistsAsync(string code, CancellationToken ct);

    /// <summary>Deletes every key of the room: room:{code}:state, room:{code}:owner, room:{code}:cmd.</summary>
    Task DeleteAsync(string code, CancellationToken ct);
}

/// <summary>Fires a callback at an absolute time on the room's clock. Tests advance a fake clock and fire
/// due callbacks deterministically (tests/…/Infrastructure/FakeTimerFactory.cs).</summary>
public interface ITimerFactory
{
    /// <summary>Calls <paramref name="callback"/> once at or after <paramref name="dueAt"/> (immediately when in
    /// the past). Disposing the handle cancels it. The callback must only post a command (it runs off-loop).</summary>
    IDisposable Schedule(DateTimeOffset dueAt, Action callback);
}

/// <summary>Told by a Room when it has shut itself down (EndLesson, TTL, linger elapsed).</summary>
public interface IRoomLifetime
{
    /// <summary>Remove the room from the registry, tombstone the code ('roomEnded' afterwards) and delete its
    /// Redis keys once <see cref="RoomClosure.SnapshotsSettled"/> completed (no snapshot write may land after
    /// the delete). Called from the room loop after the last command; must not block.</summary>
    void RoomClosed(RoomClosure closure);
}

/// <param name="Code">The room code.</param>
/// <param name="SnapshotsSettled">Completes when no snapshot write of the room is in flight any more.</param>
/// <param name="Report">EndLesson: the class-aggregate report (no player data) frozen for a short while so the
/// teacher can still fetch it; null when the room closed for another reason.</param>
/// <param name="HostTokenHash">Checks GET …/report against the frozen report (RoomTokens.Matches).</param>
public sealed record RoomClosure(string Code, Task SnapshotsSettled, Reports.Report? Report = null, string? HostTokenHash = null);
