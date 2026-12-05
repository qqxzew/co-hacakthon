// Commands into the room actor (ARCHITECTURE.md "Commands"). The hub builds them after validating input
// shape; the Room's single loop handles them one at a time. A RoomRequest<T> is answered through Reply:
// result on success, GameException(code) on a rule violation. Handlers validate first, then mutate.

using System.Text.Json.Serialization;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Void result for requests without a payload.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}

public abstract record RoomCommand
{
    /// <summary>Called by the loop after the command was handled (and the snapshot written).</summary>
    public virtual void Complete(object? result) { }

    /// <summary>Called by the loop when the handler threw (GameException, or any exception → 'invalid').</summary>
    public virtual void Fail(Exception error) { }
}

/// <summary>A command whose caller awaits a typed result.</summary>
public abstract record RoomRequest<T> : RoomCommand
{
    [JsonIgnore]
    public TaskCompletionSource<T> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override void Complete(object? result) => Reply.TrySetResult((T)result!);

    public override void Fail(Exception error) => Reply.TrySetException(error);
}

// ───────────────────────── Player (hub PlayerHub) ─────────────────────────

/// <summary>Join or resume. Attaches <paramref name="ConnectionId"/> to the player's groups (IRoomOutput.AttachPlayer).</summary>
public sealed record JoinCmd(JoinRequest Request, string ConnectionId) : RoomRequest<JoinResult>;

public sealed record RerollNickCmd(string PlayerId) : RoomRequest<RerollNickResult>;

public sealed record SetAvatarCmd(string PlayerId, AvatarChoice Choice) : RoomRequest<SetAvatarResult>;

public sealed record SetWorldsCmd(string PlayerId, IReadOnlyList<World> Worlds) : RoomRequest<Unit>;

public sealed record AnswerCmd(string PlayerId, string RoundId, Answer Answer) : RoomRequest<AnswerAck>;

public sealed record VerifyCmd(string PlayerId, string RoundId, string? CardId) : RoomRequest<VerifyResult>;

public sealed record AskFriendCmd(string PlayerId, string RoundId) : RoomRequest<AskFriendResult>;

public sealed record RespondAskCmd(string PlayerId, string AskId, bool SentIt) : RoomRequest<RespondAskResult>;

public sealed record OpenChestCmd(string PlayerId, string ChestId, int Slot) : RoomRequest<ChestItem>;

public sealed record BuyCmd(string PlayerId, ShopItemId ItemId) : RoomRequest<BuyResult>;

public sealed record ProbeActionCmd(string PlayerId, string ProbeId, ProbeAction Action) : RoomRequest<ProbeActionResult>;

/// <summary>Fire-and-forget: never rejects; over the 1 / 10 s limit it is dropped.</summary>
public sealed record ReactCmd(string PlayerId, Emoji Emoji) : RoomCommand;

public sealed record HelpRequestCmd(string PlayerId) : RoomRequest<Unit>;

// ───────────────────────── Host (hub HostHub) ─────────────────────────

/// <summary>Token checked in constant time against RoomState.HostTokenHash. Attaches the connection to the host group.</summary>
public sealed record HostJoinCmd(string HostToken, string ConnectionId) : RoomRequest<HostState>;

public sealed record StartVideoCmd : RoomRequest<Unit>;

public sealed record StartQuizCmd : RoomRequest<Unit>;

public sealed record PauseCmd : RoomRequest<Unit>;

public sealed record ResumeCmd : RoomRequest<Unit>;

public sealed record SkipRoundCmd : RoomRequest<Unit>;

public sealed record RevealNowCmd : RoomRequest<Unit>;

public sealed record StartWarmCmd : RoomRequest<Unit>;

public sealed record KickCmd(string PlayerId) : RoomRequest<Unit>;

public sealed record EndLessonCmd : RoomRequest<Unit>;

// ───────────────────────── System ─────────────────────────

/// <summary>Posted by the room's own timer at the next deadline (and once by Room.Start after a restore).
/// Processes everything due at Now; harmless when nothing is due.</summary>
public sealed record TickCmd : RoomCommand;

public enum ConnectionRole { Host, Player }

/// <summary>Posted by the hub right after a successful Join/HostJoin returned: sends the resync sequence to
/// that one connection (ARCHITECTURE.md "Resync order").</summary>
public sealed record ResyncConnectionCmd(string ConnectionId, ConnectionRole Role, string? PlayerId) : RoomCommand;

/// <summary>Hub OnDisconnectedAsync. Only flips PlayerState.Connected; the player stays (resume by sessionId).</summary>
public sealed record DisconnectedCmd(string ConnectionId, ConnectionRole Role, string? PlayerId) : RoomCommand;

/// <summary>GET /api/rooms/{code}.</summary>
public sealed record GetRoomInfoCmd : RoomRequest<Rooms.RoomInfo>;

/// <summary>GET /api/rooms/{code}/report. Fails with BadToken (→ 403) or WrongPhase (→ 409 notFinished).</summary>
public sealed record GetReportCmd(string HostToken) : RoomRequest<Reports.Report>;

/// <summary>Test/ops helper: completes once every command posted before it has been processed.</summary>
public sealed record DrainCmd : RoomRequest<Unit>;
