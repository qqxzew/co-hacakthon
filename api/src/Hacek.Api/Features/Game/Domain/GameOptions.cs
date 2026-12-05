namespace Hacek.Api.Features.Game.Domain;

/// <summary>Config section "Game" (env Game__RoundSeconds, …). Every timing and scoring constant of the lesson
/// lives here so tests can shrink them. Defaults = ARCHITECTURE.md "Timing constants" / "Scoring".</summary>
public sealed class GameOptions
{
    public const string Section = "Game";

    // ── Lesson timing ──
    /// <summary>Answer window of a normal round after unlock (spec 60–90 s).</summary>
    public int RoundSeconds { get; set; } = 60;
    /// <summary>Answer window of a domain round after unlock.</summary>
    public int DomainRoundSeconds { get; set; } = 8;
    /// <summary>Reading threshold: unlockAt = start + this.</summary>
    public int UnlockDelayMs { get; set; } = 1500;
    /// <summary>StartQuiz → first RoundStarted.</summary>
    public int IntroMs { get; set; } = 1000;
    /// <summary>RoundEnded* → Leaderboard.</summary>
    public int ResultsMs { get; set; } = 4000;
    /// <summary>When true, the Results screen stays up until the teacher presses Next/Space/Enter (SkipRound).</summary>
    public bool WaitForHostAfterRound { get; set; } = false;
    /// <summary>When true, an open round closes immediately once every participant has answered.</summary>
    public bool CloseRoundWhenAllAnswered { get; set; } = false;
    /// <summary>RoundEnded* → next RoundStarted (includes ResultsMs). Chests expire at the next round start.</summary>
    public int GapMs { get; set; } = 7000;
    public int ShopSeconds { get; set; } = 30;
    /// <summary>ShopClosed → next RoundStarted.</summary>
    public int ShopGapMs { get; set; } = 2000;
    /// <summary>Video phase length; the quiz starts automatically at its end (the teacher may start earlier).</summary>
    public int VideoSeconds { get; set; } = 90;
    /// <summary>Null (default): no video is shipped, videoUrl is omitted and the web plays its CSS cinematic.</summary>
    public string? VideoUrl { get; set; }
    /// <summary>Late joiners enter the open round only if at least this much of it remains.</summary>
    public int LateJoinCutoffSeconds { get; set; } = 10;

    // ── Rules ──
    public int MaxPlayers { get; set; } = 60;
    public int Rerolls { get; set; } = 3;
    public int VerifyCostMs { get; set; } = 3000;
    public int CheapVerifyCostMs { get; set; } = 1000;
    public int WrongStreakToLock { get; set; } = 3;
    public int LockMs { get; set; } = 5000;
    public int AskSeconds { get; set; } = 15;
    public int ReactCooldownSeconds { get; set; } = 10;
    public int EmojiFlushMs { get; set; } = 2000;

    // ── Scoring ──
    public int BasePoints { get; set; } = 1000;
    /// <summary>Max speed bonus as a share of base (≤ 0.3).</summary>
    public double SpeedBonusShare { get; set; } = 0.3;
    /// <summary>Verify bonus as a share of base (0.5 &gt; SpeedBonusShare: verify always beats speed).</summary>
    public double VerifyBonusShare { get; set; } = 0.5;
    public int TeamBonus { get; set; } = 200;
    public int AskPoints { get; set; } = 150;
    public int ProbePenalty { get; set; } = 300;
    public int BonusPerProbe { get; set; } = 200;
    public double ChestChance { get; set; } = 0.35;
    /// <summary>Comeback chest chance for the bottom 30 % after a correct answer.</summary>
    public double ComebackChestChance { get; set; } = 0.6;
    public int PriceCheapVerify { get; set; } = 1200;
    public int PriceShield { get; set; } = 1500;
    public int PriceX2 { get; set; } = 2000;
    /// <summary>Max shields a player can hold from the shop.</summary>
    public int MaxShields { get; set; } = 2;
    /// <summary>Max x2 boosts a player can hold from the shop.</summary>
    public int MaxX2 { get; set; } = 2;

    // ── Probes ──
    public int MaxProbesPerPlayer { get; set; } = 5;
    public double MaxProbeShare { get; set; } = 0.2;
    public int ProbeSpacingSeconds { get; set; } = 45;
    /// <summary>Periodic scheduler scan during the quiz.</summary>
    public int ProbeScanMs { get; set; } = 3000;
    /// <summary>"Right after a rank-up" window.</summary>
    public int RankUpWindowSeconds { get; set; } = 10;
    public int LagAutoResumeMs { get; set; } = 10000;
    public int LagSpinnerMinMs { get; set; } = 4000;
    public int LagSpinnerMaxMs { get; set; } = 6000;
    /// <summary>Lag resolved → supportRestore delivered after this delay (same episode, exempt from spacing).</summary>
    public int SupportRestoreDelayMs { get; set; } = 2000;

    // ── Lifetime ──
    public int RoomTtlMinutes { get; set; } = 180;
    /// <summary>Lifetime of a room left in 'ended' (only a restored old snapshot can be). EndLesson itself closes
    /// the room at once; its frozen class report stays fetchable this long.</summary>
    public int EndedLingerMinutes { get; set; } = 30;

    // ── Capacity (abuse limits; process memory only) ──
    /// <summary>Live rooms per replica; POST /api/rooms answers 503 'unavailable' above it.</summary>
    public int MaxRooms { get; set; } = 200;
    /// <summary>Room creations per client address per minute (POST /api/rooms → 429 'rateLimited'); 0 = off.
    /// Addresses are kept in memory only and never logged.</summary>
    public int RoomCreatesPerMinute { get; set; } = 10;
    /// <summary>Live connections per player; attaching one more detaches the oldest.</summary>
    public int MaxConnectionsPerPlayer { get; set; } = 3;

    // ── Snapshots ──
    /// <summary>Minor changes (answers, probe actions…) are written at most this often; phase, step, round,
    /// pause and roster changes are written at once. Writes never block the room loop.</summary>
    public int SnapshotCoalesceMs { get; set; } = 500;

    /// <summary>Base of RoomCreated.joinUrl, e.g. "https://hacek.example" → "https://hacek.example/play/K7M2QX".
    /// Empty → relative "/play/{code}".</summary>
    public string PublicBaseUrl { get; set; } = "";
}
