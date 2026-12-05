// The complete, serializable state of one room (ARCHITECTURE.md "RoomState"). Everything needed to resume a
// room on any replica lives here: the actor (Room.cs) holds no other mutable state. Serialized with
// RoomStateJson (HacekJson rules) to Redis room:{code}:state after every processed command, TTL 3 h.
//
// Rules for everyone who touches it:
// - Plain data: public get/set, parameterless construction, collections initialised. No logic beyond lookups.
// - Times are absolute UTC DateTimeOffset truncated to milliseconds (RoomContext.Now already is).
// - Every future deadline must be listed in Deadlines.Next and Deadlines.ShiftForPause. Adding a deadline
//   field = updating both (integrator).
// - Player data never leaves process memory and Redis (root CLAUDE.md rule 1): never log anything from here
//   except Code and counts.
// - Field ownership (who writes what) is in ARCHITECTURE.md "State ownership".

using Hacek.Engine;

namespace Hacek.Api.Features.Game.Domain;

public sealed class RoomState
{
    public int SchemaVersion { get; set; } = 1;

    public string Code { get; set; } = "";

    /// <summary>SHA-256 of the host token, base64url (RoomTokens.Hash). The raw token is never stored.</summary>
    public string HostTokenHash { get; set; } = "";

    public string TeacherTokenHash { get; set; } = "";

    public HostSettings Settings { get; set; } = new(8, 20, true, true);

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>CreatedAt + Game:RoomTtlMinutes (3 h). Never shifted by pauses. Also the Redis key expiry.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>When the phase became 'ended'. Dispose at EndedAt + Game:EndedLingerMinutes.</summary>
    public DateTimeOffset? EndedAt { get; set; }

    public Phase Phase { get; set; } = Phase.Lobby;

    /// <summary>video: auto-start of the quiz; quiz: the hard reveal (= Quiz.HardRevealAt); otherwise null.</summary>
    public DateTimeOffset? PhaseEndsAt { get; set; }

    public PauseState Pause { get; set; } = new();

    public RngState Rng { get; set; } = new();

    public IdCounters Ids { get; set; } = new();

    /// <summary>Join order. Kicked players are removed (their session goes to <see cref="KickedSessions"/>).</summary>
    public List<PlayerState> Players { get; set; } = [];

    /// <summary>sessionId → playerId (reconnect = same sessionId → same player).</summary>
    public Dictionary<string, string> Sessions { get; set; } = [];

    public HashSet<string> KickedSessions { get; set; } = [];

    public QuizState Quiz { get; set; } = new();

    public ProbeBook Probes { get; set; } = new();

    /// <summary>Pending asks (AskFriend and gift 'ask'). Resolved asks are removed.</summary>
    public List<AskState> Asks { get; set; } = [];

    /// <summary>Unopened chest offers. Opened or expired chests are removed.</summary>
    public List<ChestState> Chests { get; set; } = [];

    public EmojiState Emoji { get; set; } = new();

    /// <summary>Anonymous help flag (HelpRequest). Never per player.</summary>
    public bool HelpRequested { get; set; }

    /// <summary>Built once when entering 'reveal'; re-sent verbatim on resync.</summary>
    public RevealState? Reveal { get; set; }

    public PlayerState? FindPlayer(string playerId) => Players.Find(p => p.PlayerId == playerId);

    public PlayerState? FindBySession(string sessionId) =>
        Sessions.TryGetValue(sessionId, out var id) ? FindPlayer(id) : null;

    /// <summary>Players counted in class aggregates (reveal counters, report, class prior): everyone except the teacher.</summary>
    public IEnumerable<PlayerState> Students() => Players.Where(p => !p.IsTeacher);
}

public sealed class PauseState
{
    public bool IsPaused { get; set; }
    public DateTimeOffset? PausedAt { get; set; }
    /// <summary>Sum of finished pauses in ms (the hard reveal already includes it: deadlines are shifted on resume).</summary>
    public long TotalPausedMs { get; set; }
}

/// <summary>Seeded RNG state: value i = SplitMix64(Seed + i·γ). Restoring a snapshot continues the exact sequence.</summary>
public sealed class RngState
{
    public ulong Seed { get; set; }
    public ulong Counter { get; set; }
}

/// <summary>Monotonic id counters. Ids: players "p{n}", rounds "r{n}", probes "pr{n}", asks "a{n}", chests "c{n}".</summary>
public sealed class IdCounters
{
    public int Player { get; set; }
    public int Round { get; set; }
    public int Probe { get; set; }
    public int Ask { get; set; }
    public int Chest { get; set; }
}

// ───────────────────────── Players ─────────────────────────

public sealed class PlayerState
{
    public string PlayerId { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string Nick { get; set; } = "";
    public int RerollsLeft { get; set; }
    public Avatar Avatar { get; set; } = new(AvatarKind.Skin, "default-1");
    /// <summary>The player's picks (SetWorlds). Empty = no preference (all worlds).</summary>
    public List<World> Worlds { get; set; } = [];
    public bool IsTeacher { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    /// <summary>Informational (at least one live connection). Never affects game logic.</summary>
    public bool Connected { get; set; }

    // Scoring (rounds-scoring)
    public int Score { get; set; }
    /// <summary>Points taken by probe penalties; returned at the reveal.</summary>
    public int PointsLostToProbes { get; set; }
    public int CorrectStreak { get; set; }
    /// <summary>Consecutive wrong submissions (a changed answer counts). Reset on a right one or when the lock fires.</summary>
    public int WrongStreak { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public PlayerInventory Inventory { get; set; } = new();
    /// <summary>Current competition rank (1 = best); 0 before the first ranking.</summary>
    public int Rank { get; set; }
    public int PrevRank { get; set; }
    public DateTimeOffset? LastRankImprovedAt { get; set; }

    // Content selection (rounds-scoring)
    public int PersonalRounds { get; set; }
    public HashSet<string> SeenScenarioIds { get; set; } = [];
    public List<QuizEvent> QuizLog { get; set; } = [];

    // Engine (written only through IEngine)
    public PlayerArms Arms { get; set; } = new();

    // Probes (probes)
    public int ProbeCount { get; set; }
    public DateTimeOffset? LastProbeAt { get; set; }
    /// <summary>Earliest moment the scheduler considers this player for the next probe.</summary>
    public DateTimeOffset? NextProbeAt { get; set; }
    /// <summary>A reward pick waiting for this player's next chest (smsCode via "Swap s TOP 1").</summary>
    public bool ChestProbeWanted { get; set; }
    /// <summary>An authority pick waiting for the next lag batch.</summary>
    public bool LagWanted { get; set; }
    public bool PhotoClicked { get; set; }
    public List<ProbeEvent> EventLog { get; set; } = [];
    /// <summary>Lookalike used in this player's gift probe (reveal card 3).</summary>
    public LookalikeRecord? GiftLookalike { get; set; }

    // Misc
    public DateTimeOffset? LastReactAt { get; set; }

    /// <summary>Awarded only at the reveal (stealth).</summary>
    public List<string> Cosmetics { get; set; } = [];

    public PlayerPublic ToPublic(TeamColor? team = null) => new(PlayerId, Nick, Avatar, [.. Cosmetics], team);
}

public sealed class PlayerInventory
{
    public int Shields { get; set; }
    public int X2 { get; set; }
    public bool CheapVerify { get; set; }

    public Inventory ToContract() => new(Shields, X2, CheapVerify);
}

/// <summary>One graded quiz outcome for an arm (scam scenarios only). Feeds the report's "fell at least once".</summary>
public sealed class QuizEvent
{
    public DateTimeOffset At { get; set; }
    public string RoundId { get; set; } = "";
    public Trigger Trigger { get; set; }
    public Outcome Outcome { get; set; }
}

/// <summary>Probe event log entry (api/CLAUDE.md "Event log"). <see cref="Context"/> is display-only and is
/// NEVER fed to the engine.</summary>
public sealed class ProbeEvent
{
    public string ProbeId { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public ProbeKind Kind { get; set; }
    /// <summary>Null for photoUpload (no arm).</summary>
    public Trigger? Trigger { get; set; }
    /// <summary>Fell | Resisted | Verified | Timeout (never Partial).</summary>
    public Outcome Outcome { get; set; }
    public string? Context { get; set; }
    /// <summary>Points actually deducted by this probe (0 unless Fell).</summary>
    public int PointsLost { get; set; }
    /// <summary>Verified through Ask (gift 'ask') → shieldPin badge.</summary>
    public bool ViaAsk { get; set; }
}

public sealed class LookalikeRecord
{
    public string Original { get; set; } = "";
    public string Fake { get; set; } = "";
}

// ───────────────────────── Quiz ─────────────────────────

public enum QuizStep
{
    /// <summary>Not in quiz.</summary>
    None,
    /// <summary>After StartQuiz, before round 1 (Game:IntroMs).</summary>
    Intro,
    /// <summary>A round is open until its EndsAt.</summary>
    RoundOpen,
    /// <summary>RoundEnded* sent; Leaderboard goes out at StepEndsAt (Game:ResultsMs).</summary>
    Results,
    /// <summary>Leaderboard sent; next round (or shop) at StepEndsAt.</summary>
    Gap,
    /// <summary>Shop open until StepEndsAt (Game:ShopSeconds).</summary>
    Shop,
    /// <summary>After ShopClosed, before the next round (Game:ShopGapMs).</summary>
    ShopGap,
    /// <summary>No round left that fits before the hard reveal; waiting for reveal.</summary>
    Done,
}

public sealed class QuizState
{
    public DateTimeOffset? StartedAt { get; set; }
    /// <summary>quizStart + quizMinutes, shifted by every pause. Mirrors PhaseEndsAt while in quiz.</summary>
    public DateTimeOffset? HardRevealAt { get; set; }
    public RoundPlan Plan { get; set; } = new();
    /// <summary>Index into Plan.Rounds of the next round to start.</summary>
    public int NextPlanIndex { get; set; }
    public QuizStep Step { get; set; }
    public DateTimeOffset? StepEndsAt { get; set; }
    /// <summary>The open round, or the last ended one during Results/Gap/Shop (resync of RoundEnded*).</summary>
    public RoundState? Current { get; set; }
    public List<RoundSummary> History { get; set; } = [];
    public HashSet<string> SeenCommonScenarioIds { get; set; } = [];
}

/// <summary>Built once at StartQuiz by LessonScheduler.BuildPlan.</summary>
public sealed class RoundPlan
{
    public List<PlannedRound> Rounds { get; set; } = [];
}

public sealed class PlannedRound
{
    /// <summary>1-based, = RoundStarted*.index.</summary>
    public int Index { get; set; }
    public RoundKind Kind { get; set; }
    public RoundMode Mode { get; set; }
    public List<Modifier> Modifiers { get; set; } = [];
    public bool SecretLabel { get; set; }
    /// <summary>A 30 s shop break follows this round.</summary>
    public bool ShopAfter { get; set; }
}

public sealed class RoundState
{
    public string RoundId { get; set; } = "";
    public int Index { get; set; }
    /// <summary>Plan length as announced (RoundStarted*.total); not reduced when the hard reveal cuts rounds.</summary>
    public int Total { get; set; }
    public RoundKind Kind { get; set; }
    public RoundMode Mode { get; set; }
    public List<Modifier> Modifiers { get; set; } = [];
    public bool SecretLabel { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset UnlockAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    /// <summary>Answer window length (EndsAt − UnlockAt at start). Fixed: pauses shift the deadlines, not this,
    /// so the speed bonus stays comparable across a paused round. 0 in snapshots from before the field.</summary>
    public long WindowMs { get; set; }
    public bool Ended { get; set; }
    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>Common rounds: the one content everybody sees, and its key. Null in personal rounds.</summary>
    public RoundContent? CommonContent { get; set; }
    public AnswerKey? CommonKey { get; set; }

    /// <summary>Team rounds: playerId → team.</summary>
    public Dictionary<string, TeamColor>? Teams { get; set; }
    /// <summary>Team rounds, filled at close.</summary>
    public Dictionary<TeamColor, int>? TeamScores { get; set; }

    /// <summary>Participants (players present at start, plus late joiners). playerId → entry.</summary>
    public Dictionary<string, PlayerRoundState> Players { get; set; } = [];

    /// <summary>What this participant sees: personal content, else the common content.</summary>
    public RoundContent ContentFor(PlayerRoundState entry) =>
        entry.Content ?? CommonContent ?? throw new InvalidOperationException("Round has no content.");

    public AnswerKey KeyFor(PlayerRoundState entry) =>
        entry.Key ?? CommonKey ?? throw new InvalidOperationException("Round has no answer key.");
}

public sealed class PlayerRoundState
{
    /// <summary>Cap of <see cref="Submissions"/>: answers are changeable until endsAt, so the list is bounded.</summary>
    public const int MaxSubmissions = 20;

    /// <summary>Personal rounds only (common rounds use RoundState.CommonContent).</summary>
    public RoundContent? Content { get; set; }
    public AnswerKey? Key { get; set; }
    public RoundCard? Card { get; set; }
    /// <summary>Personal rounds: the engine's pick (the arm under test).</summary>
    public Trigger? PickedTrigger { get; set; }
    public World? World { get; set; }
    public int Level { get; set; }
    /// <summary>Personal friend rounds with sender.looksLikeClassmate: the real classmate whose one-letter
    /// lookalike is shown as sender (AskFriend target). Null otherwise → AskFriend is 'invalid'.</summary>
    public string? ClassmateId { get; set; }
    /// <summary>The most recent submissions, oldest first, capped at <see cref="MaxSubmissions"/> (the last one
    /// scores). Older ones are dropped; <see cref="PriorWrong"/> keeps what scoring needs from them.</summary>
    public List<Submission> Submissions { get; set; } = [];
    /// <summary>Some submission before the current last one was wrong (feeds PARTIAL), also for dropped ones.</summary>
    public bool PriorWrong { get; set; }
    /// <summary>domain/bet/blitz after the first submission.</summary>
    public bool Final { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public List<string> VerifiedCardIds { get; set; } = [];
    public string? AskId { get; set; }

    // Filled at close
    public RoundResult? Result { get; set; }
    public int PointsGained { get; set; }
    public Dictionary<string, bool>? CardResults { get; set; }
    public string? ChestId { get; set; }
}

public sealed class Submission
{
    public DateTimeOffset At { get; set; }
    /// <summary>Active answer time left when submitted (EndsAt − At, EndsAt already shifted by earlier pauses).
    /// Null in snapshots from before the field.</summary>
    public long? RemainingMs { get; set; }
    public Answer Answer { get; set; } = new TapAnswer("");
    public bool Correct { get; set; }
}

/// <summary>Server-side answer key for one round content. Never sent during a round.</summary>
public sealed class AnswerKey
{
    /// <summary>Scenario ids used (1, or one per blitz card).</summary>
    public List<string> ScenarioIds { get; set; } = [];
    public bool IsScam { get; set; }
    /// <summary>Arm under test (null for legit / domain).</summary>
    public Trigger? Trigger { get; set; }
    public List<string> FlagZoneIds { get; set; } = [];
    public string? CorrectOptionId { get; set; }
    /// <summary>var: the first item containing a flag zone (any flagged item is accepted).</summary>
    public string? CorrectItemId { get; set; }
    /// <summary>var: every item containing a flag zone.</summary>
    public List<string> FlaggedItemIds { get; set; } = [];
    public List<BlitzCardKey>? Cards { get; set; }
    public Breakdown? Breakdown { get; set; }
    /// <summary>Verify answer for non-blitz rounds.</summary>
    public VerifyResult? Verify { get; set; }
}

public sealed class BlitzCardKey
{
    public string CardId { get; set; } = "";
    public string ScenarioId { get; set; } = "";
    public bool IsScam { get; set; }
    public Trigger? Trigger { get; set; }
    public List<string> FlagZoneIds { get; set; } = [];
    public VerifyResult Verify { get; set; } = new("", null);
}

/// <summary>Compact record of an ended round (content dropped).</summary>
public sealed class RoundSummary
{
    public string RoundId { get; set; } = "";
    public int Index { get; set; }
    public RoundKind Kind { get; set; }
    public RoundMode Mode { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset EndedAt { get; set; }
    public int Answered { get; set; }
    public int Players { get; set; }
}

// ───────────────────────── Probes, asks, chests, emoji ─────────────────────────

public sealed class ProbeBook
{
    public List<ProbeState> Open { get; set; } = [];
    /// <summary>Scheduled deliveries (supportRestore right after a lag).</summary>
    public List<PendingProbe> Pending { get; set; } = [];
    /// <summary>Probe events delivered to the whole class (RevealHost.messagesCount). photoUpload not counted.</summary>
    public int Delivered { get; set; }
    /// <summary>Next periodic scheduler scan during the quiz.</summary>
    public DateTimeOffset? NextScanAt { get; set; }
}

public sealed class ProbeState
{
    public string ProbeId { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public ProbeKind Kind { get; set; }
    public Trigger? Trigger { get; set; }
    public DateTimeOffset DeliveredAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public ProbePayload Payload { get; set; } = new CrowdBonusPayload("", 0);
    /// <summary>Display-only context computed at delivery ("4 s po postupu na 2. místo"). Never fed to the engine.</summary>
    public string? Context { get; set; }
    /// <summary>gift: the real classmate whose lookalike is fromNick (ask target).</summary>
    public string? ClassmateId { get; set; }
    public Probe ToContract() => new(ProbeId, ExpiresAt, Payload);
}

public sealed class PendingProbe
{
    public string PlayerId { get; set; } = "";
    public ProbeKind Kind { get; set; }
    public Trigger? Trigger { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public string? Context { get; set; }
}

public enum AskOrigin { Round, Gift }

public sealed class AskState
{
    public string AskId { get; set; } = "";
    public AskOrigin Origin { get; set; }
    public string AskerId { get; set; } = "";
    /// <summary>The real classmate who gets AskRequest.</summary>
    public string TargetId { get; set; } = "";
    public string Quote { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string? RoundId { get; set; }
    public string? ProbeId { get; set; }

    public AskRequest ToRequest(string askerNick) => new(AskId, askerNick, Quote, ExpiresAt);
}

public sealed class ChestState
{
    public string ChestId { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public string RoundId { get; set; } = "";
    public DateTimeOffset OfferedAt { get; set; }
    /// <summary>The next round's start (or phase change), whichever first.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
    /// <summary>Whatever slot is picked yields ChestProbe and the smsCode probe follows.</summary>
    public bool ProbeArmed { get; set; }
}

public sealed class EmojiState
{
    /// <summary>Reactions collected since the last EmojiBurst flush.</summary>
    public Dictionary<Emoji, int> Pending { get; set; } = [];
    public DateTimeOffset? FlushAt { get; set; }
}

public sealed class RevealState
{
    public DateTimeOffset BuiltAt { get; set; }
    public RevealHost Host { get; set; } = new(0, [], [], null, null, 0, [], []);
    /// <summary>playerId → card deck.</summary>
    public Dictionary<string, RevealPlayer> Players { get; set; } = [];
}
