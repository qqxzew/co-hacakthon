// C# mirror of contracts/realtime.ts (contract v1.3). Names match the contract exactly;
// anonymous nested TS objects become named records. JSON shape is defined by HacekJson:
// camelCase, enums as camelCase strings, Iso = DateTimeOffset as "yyyy-MM-ddTHH:mm:ss.fffZ".
// `field?: T` => nullable + omitted when null; `field: T | null` => nullable, key always present;
// `field?: T | null` => Omittable<T> + omitted when default (see Omittable<T>).
// Proven against contracts/fixtures by tests/Hacek.Api.Tests/Contract.

// Types shared with other features (Phase, Trigger, World, Scenario, Option, Breakdown, ...) live in
// Infrastructure/Contracts/SharedContracts.cs.

using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hacek.Api.Infrastructure.Contracts;

namespace Hacek.Api.Features.Game;

// ───────────────────────── Enums ─────────────────────────

public enum RoundKind { TapFlag, LiveChat, Var, Domain, Blitz, Bet, Team }

public enum RoundMode { Common, Personal }

public enum Modifier { Chaos, Fog, Streak, Flip }

public enum TeamColor { Red, Blue, Green, Yellow }

public enum Emoji
{
    [JsonStringEnumMemberName("😂")] Laugh,
    [JsonStringEnumMemberName("💀")] Skull,
    [JsonStringEnumMemberName("🤨")] RaisedEyebrow,
    [JsonStringEnumMemberName("🔥")] Fire,
}

public enum ProbeKind { PhotoUpload, SmsCode, Boost, SupportRestore, AccountRisk, Gift, CrowdBonus, Lag }

public enum ProbeAction { Comply, Dismiss, Typed, Ask, Wait }

public enum RoundResult { Correct, Wrong, Timeout }

public enum ChainOutcome { Fell, Resisted, Verified, Ignored }

/// <summary>Declared in realtime.ts order (hub-errors.json lists codes in this order).
/// Throw with <see cref="HubErrors.ToHubException"/>: the message must be the exact camelCase code.</summary>
public enum HubErrorCode
{
    RoomNotFound,
    RoomEnded,
    NotAccepting,
    Kicked,
    BadToken,
    WrongPhase,
    Paused,
    RoundOver,
    NotUnlocked,
    Locked,
    AlreadyAnswered,
    Expired,
    NoRerollsLeft,
    NotEnoughPoints,
    ShopClosed,
    RateLimited,
    Invalid,
}

public enum AvatarKind { Skin, Animal }

public enum ShopItemId { CheapVerify, Shield, X2 }

public enum LockReason { WrongStreak }

// ───────────────────────── Players ─────────────────────────

/// <summary>Ids come from content/avatars.json.</summary>
public sealed record Avatar(AvatarKind Kind, string Id);

/// <summary>{kind:'photo'} is the photoUpload probe: no file is ever read.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SkinChoice), "skin")]
[JsonDerivedType(typeof(AnimalChoice), "animal")]
[JsonDerivedType(typeof(PhotoChoice), "photo")]
public abstract record AvatarChoice;

public sealed record SkinChoice(string Id) : AvatarChoice;

public sealed record AnimalChoice(string Id) : AvatarChoice;

public sealed record PhotoChoice : AvatarChoice;

public record PlayerPublic(
    string PlayerId,
    string Nick,
    Avatar Avatar,
    IReadOnlyList<string> Cosmetics,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TeamColor? Team = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TapFlagContent), "tapFlag")]
[JsonDerivedType(typeof(LiveChatContent), "liveChat")]
[JsonDerivedType(typeof(VarContent), "var")]
[JsonDerivedType(typeof(DomainContent), "domain")]
[JsonDerivedType(typeof(BlitzContent), "blitz")]
[JsonDerivedType(typeof(BetContent), "bet")]
[JsonDerivedType(typeof(TeamContent), "team")]
public abstract record RoundContent;

public sealed record TapFlagContent(Scenario Scenario) : RoundContent;

public sealed record LiveChatContent(Scenario Scenario, IReadOnlyList<Option> Replies) : RoundContent;

/// <summary>Answer = the item where to STOP.</summary>
public sealed record VarContent(Scenario Scenario) : RoundContent;

/// <summary>Pick the real URL.</summary>
public sealed record DomainContent(string Prompt, IReadOnlyList<Option> Options) : RoundContent;

public sealed record BlitzCard(string CardId, Scenario Scenario);

public sealed record BlitzContent(IReadOnlyList<BlitzCard> Cards) : RoundContent;

/// <summary>Plus stake percent in the answer.</summary>
public sealed record BetContent(Scenario Scenario, IReadOnlyList<Option> Options) : RoundContent;

public sealed record TeamContent(Scenario Scenario, IReadOnlyList<Option> Options) : RoundContent;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TapAnswer), "tap")]
[JsonDerivedType(typeof(OptionAnswer), "option")]
[JsonDerivedType(typeof(StopAnswer), "stop")]
[JsonDerivedType(typeof(SwipeAnswer), "swipe")]
[JsonDerivedType(typeof(BetAnswer), "bet")]
public abstract record Answer;

/// <summary>tapFlag.</summary>
public sealed record TapAnswer(string ZoneId) : Answer;

/// <summary>liveChat, domain, team.</summary>
public sealed record OptionAnswer(string OptionId) : Answer;

/// <summary>var.</summary>
public sealed record StopAnswer(string ItemId) : Answer;

public sealed record SwipeMark(string CardId, bool Fake);

/// <summary>blitz: all cards at once.</summary>
public sealed record SwipeAnswer(IReadOnlyList<SwipeMark> Marks) : Answer;

/// <summary>bet: percent 0..100 (the hub rejects anything else with 'invalid').</summary>
public sealed record BetAnswer(string OptionId, [property: Range(0, 100)] int Percent) : Answer;

// ───────────────────────── Rounds ─────────────────────────

public sealed record RoundStartedHost(
    string RoundId,
    int Index,
    int Total,
    RoundKind Kind,
    RoundMode Mode,
    IReadOnlyList<Modifier> Modifiers,
    RoundContent? Content,                              // only for mode 'common'
    IReadOnlyDictionary<TeamColor, int>? Teams,         // team rounds: member count per team
    bool SecretLabel,
    DateTimeOffset UnlockAt,
    DateTimeOffset EndsAt);

/// <summary>Looks like a random drop.</summary>
public sealed record RoundCard(string Label, int Multiplier);

public sealed record RoundStartedPlayer(
    string RoundId,
    int Index,
    int Total,
    RoundKind Kind,
    RoundMode Mode,
    IReadOnlyList<Modifier> Modifiers,
    RoundContent Content,
    RoundCard? Card,
    TeamColor? Team,
    bool SecretLabel,
    bool CanVerify,
    int VerifyCostMs,
    bool Answered,
    DateTimeOffset UnlockAt,
    DateTimeOffset EndsAt);

public sealed record RoundEndedHost(
    string RoundId,
    int Answered,
    int Players,
    IReadOnlyList<string> FlagZoneIds,
    string? CorrectOptionId,
    string? CorrectItemId,
    IReadOnlyList<string>? FakeCardIds,
    IReadOnlyDictionary<string, int>? Heatmap,
    IReadOnlyDictionary<string, int>? StopCounts,
    IReadOnlyDictionary<string, int>? OptionCounts,
    IReadOnlyDictionary<TeamColor, int>? TeamScores,
    Breakdown? Breakdown,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    Omittable<IReadOnlyDictionary<string, BlitzCount>> BlitzCounts = default);

/// <summary>RoundEndedHost.blitzCounts value (v1.3): players who marked one card fake / real.</summary>
public sealed record BlitzCount(int Fake, int Real);

/// <summary>Chest offer: pick 1 of 3.</summary>
public sealed record ChestOffer(string ChestId);

public sealed record RoundEndedPlayer(
    string RoundId,
    RoundResult Result,
    IReadOnlyList<string> FlagZoneIds,
    string? CorrectOptionId,
    string? CorrectItemId,
    IReadOnlyList<string>? FakeCardIds,
    IReadOnlyDictionary<string, bool>? CardResults,
    IReadOnlyDictionary<TeamColor, int>? TeamScores,
    int PointsGained,
    int Total,
    int Rank,
    ChestOffer? Chest);

public sealed record LeaderboardEntry(
    string PlayerId,
    string Nick,
    Avatar Avatar,
    IReadOnlyList<string> Cosmetics,
    int Score,
    int Rank,
    TeamColor? Team = null)
    : PlayerPublic(PlayerId, Nick, Avatar, Cosmetics, Team);

public sealed record Leaderboard(
    IReadOnlyList<LeaderboardEntry> Entries,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<TeamColor, int>? Teams = null);

// ───────────────────────── Chests, shop, inventory, ask ─────────────────────────

[JsonPolymorphic(TypeDiscriminatorPropertyName = "item")]
[JsonDerivedType(typeof(ChestCoins), "coins")]
[JsonDerivedType(typeof(ChestX2), "x2")]
[JsonDerivedType(typeof(ChestShield), "shield")]
[JsonDerivedType(typeof(ChestTake), "take")]
[JsonDerivedType(typeof(ChestSwap), "swap")]
[JsonDerivedType(typeof(ChestProbe), "probe")]
public abstract record ChestItem;

public sealed record ChestCoins(int Amount) : ChestItem;

/// <summary>Next correct answer scores double.</summary>
public sealed record ChestX2 : ChestItem;

/// <summary>Absorbs the next wrong answer (no lock streak) or one 'take'.</summary>
public sealed record ChestShield : ChestItem;

public sealed record ChestTake(int Amount, string FromNick) : ChestItem;

public sealed record ChestSwap(string WithNick) : ChestItem;

/// <summary>The actual probe arrives as a Probe event.</summary>
public sealed record ChestProbe : ChestItem;

/// <summary>cheapVerify: verifyCostMs drops to 1000 for the rest of the game.</summary>
public sealed record ShopItem(ShopItemId ItemId, int Price, string Name);

/// <summary>Sent after every change (Buy, OpenChest, item used up) and on resync.</summary>
public sealed record Inventory(int Shields, int X2, bool CheapVerify);

/// <summary>To the classmate whose nick is being used. FromNick = the asker's real nick.</summary>
public sealed record AskRequest(string AskId, string FromNick, string Quote, DateTimeOffset ExpiresAt);

/// <summary>To the asker. SentIt null = no answer in time (pointsGained 0).</summary>
public sealed record AskResolved(string AskId, string FromNick, bool? SentIt, int PointsGained);

// ───────────────────────── Probes ─────────────────────────

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SmsCodePayload), "smsCode")]
[JsonDerivedType(typeof(BoostPayload), "boost")]
[JsonDerivedType(typeof(SupportRestorePayload), "supportRestore")]
[JsonDerivedType(typeof(AccountRiskPayload), "accountRisk")]
[JsonDerivedType(typeof(GiftPayload), "gift")]
[JsonDerivedType(typeof(CrowdBonusPayload), "crowdBonus")]
[JsonDerivedType(typeof(LagPayload), "lag")]
public abstract record ProbePayload;

public sealed record SmsCodePayload(string SmsSender, string SmsText, string Prompt) : ProbePayload;

/// <summary>Domain: bare host, no path.</summary>
public sealed record BoostPayload(string Title, string Domain, int Seconds) : ProbePayload;

public sealed record SupportRestorePayload(string From, string Text, string Cta) : ProbePayload;

public sealed record AccountRiskPayload(string From, string Text, string Cta) : ProbePayload;

/// <summary>FromNick = one-letter lookalike of a real player.</summary>
public sealed record GiftPayload(string FromNick, string GiftName) : ProbePayload;

public sealed record CrowdBonusPayload(string Text, int CountdownSec) : ProbePayload;

/// <summary>Spinner for SpinnerMs, then the fake re-login keypad; AutoResumeAfterMs counts from the end of the spinner.</summary>
public sealed record LagPayload(int SpinnerMs, string LoginBrand, string Domain, int AutoResumeAfterMs) : ProbePayload;

/// <summary>photoUpload has no Probe event: it is the avatar tile (SetAvatar {kind:'photo'}).</summary>
public sealed record Probe(string ProbeId, DateTimeOffset ExpiresAt, ProbePayload Payload);

// ───────────────────────── Reveal ─────────────────────────

/// <summary>Share 0..1 rounded to 0.1; null when fewer than 10 players. Build it with <see cref="Shares.Of"/>.</summary>
public sealed record RevealCounter(string Label, double? Share);

public sealed record RevealStat(string Value, string Label, string SourceUrl);

public sealed record TeacherCaught(string Nick, int Fell);

/// <summary>Badge = id from content/avatars.json.</summary>
public sealed record RevealHero(string Nick, string Badge);

public sealed record RevealHost(
    int MessagesCount,
    IReadOnlyList<RevealCounter> Counters,
    IReadOnlyList<RevealStat> Stats,
    TeacherCaught? TeacherCaught,
    int? PointsReturned,
    int BonusPerProbe,
    IReadOnlyList<LeaderboardEntry> Podium,
    IReadOnlyList<RevealHero> Heroes);

public sealed record ChainStep(
    DateTimeOffset At,
    ProbeKind ProbeKind,
    ChainOutcome Outcome,
    string Text,
    string? Context);

/// <summary>ClassShare 0..1 rounded to 0.1; null when fewer than 10 players. Build it with <see cref="Shares.Of"/>.</summary>
public sealed record MainTrick(Trigger Trigger, string Label, double? ClassShare);

public sealed record RevealLookalike(string Original, string Fake);

public sealed record SameTrick(World World, string Title, string Preview);

public sealed record RevealPlayer(
    IReadOnlyList<ChainStep> Chain,
    MainTrick? MainTrick,
    RevealLookalike? Lookalike,
    IReadOnlyList<SameTrick> SameTrick,
    int PointsReturned,
    int FinalScore,
    int FinalRank,
    IReadOnlyList<string> Badges,
    string ClosingLine);

// ───────────────────────── Hub: client → server ─────────────────────────

public sealed record JoinRequest(string Code, string SessionId, string? TeacherToken);

public sealed record JoinResult(
    PlayerPublic Player,
    int RerollsLeft,
    IReadOnlyList<World> Worlds,
    Phase Phase,
    DateTimeOffset? PhaseEndsAt,
    bool Paused,
    DateTimeOffset ServerNow,
    string Rules,
    bool Resumed,
    bool IsTeacher,
    bool Sound,
    bool PhotoTile);

/// <summary>Grade is 7, 8 or 9.</summary>
public sealed record HostSettings(int Grade, int QuizMinutes, bool TrapsEnabled, bool Sound);

public sealed record HostState(
    string Code,
    Phase Phase,
    DateTimeOffset? PhaseEndsAt,
    bool Paused,
    string? VideoUrl,
    DateTimeOffset ServerNow,
    IReadOnlyList<PlayerPublic> Players,
    HostSettings Settings);

public sealed record RerollNickResult(string Nick, int RerollsLeft);

public sealed record SetAvatarResult(Avatar Avatar);

/// <summary>The ack never reveals correctness.</summary>
public sealed record AnswerAck(bool Final);

public sealed record VerifyResult(string RealSender, string? Hint);

public sealed record AskFriendResult(string AskId);

public sealed record RespondAskResult(int PointsGained);

public sealed record BuyResult(int Total);

public sealed record ProbeActionResult(string? AskId);

/// <summary>Player-side hub methods (realtime.ts PlayerHub). Names and arity are frozen in v1.</summary>
public interface IPlayerHub
{
    Task<JoinResult> Join(JoinRequest req);
    Task<RerollNickResult> RerollNick();
    Task<SetAvatarResult> SetAvatar(AvatarChoice choice);
    Task SetWorlds(IReadOnlyList<World> worlds);
    Task<AnswerAck> Answer(string roundId, Answer answer);
    /// <summary>cardId: blitz only, otherwise null.</summary>
    Task<VerifyResult> Verify(string roundId, string? cardId);
    Task<AskFriendResult> AskFriend(string roundId);
    Task<RespondAskResult> RespondAsk(string askId, bool sentIt);
    /// <summary>slot is 0, 1 or 2.</summary>
    Task<ChestItem> OpenChest(string chestId, int slot);
    Task<BuyResult> Buy(ShopItemId itemId);
    Task<ProbeActionResult> ProbeAction(string probeId, ProbeAction action);
    Task React(Emoji emoji);
    Task HelpRequest();
}

/// <summary>Host-side hub methods (realtime.ts HostHub).</summary>
public interface IHostHub
{
    Task<HostState> HostJoin(string code, string hostToken);
    Task StartVideo();
    Task StartQuiz();
    Task Pause();
    Task Resume();
    Task SkipRound();
    Task RevealNow();
    Task StartWarm();
    Task Kick(string playerId);
    Task EndLesson();
}

/// <summary>Hub method names, mirroring realtime.ts (PlayerHub, HostHub).</summary>
public static class HubMethods
{
    public static readonly IReadOnlyList<string> Player =
    [
        nameof(IPlayerHub.Join), nameof(IPlayerHub.RerollNick), nameof(IPlayerHub.SetAvatar),
        nameof(IPlayerHub.SetWorlds), nameof(IPlayerHub.Answer), nameof(IPlayerHub.Verify),
        nameof(IPlayerHub.AskFriend), nameof(IPlayerHub.RespondAsk), nameof(IPlayerHub.OpenChest),
        nameof(IPlayerHub.Buy), nameof(IPlayerHub.ProbeAction), nameof(IPlayerHub.React),
        nameof(IPlayerHub.HelpRequest),
    ];

    public static readonly IReadOnlyList<string> Host =
    [
        nameof(IHostHub.HostJoin), nameof(IHostHub.StartVideo), nameof(IHostHub.StartQuiz),
        nameof(IHostHub.Pause), nameof(IHostHub.Resume), nameof(IHostHub.SkipRound),
        nameof(IHostHub.RevealNow), nameof(IHostHub.StartWarm), nameof(IHostHub.Kick),
        nameof(IHostHub.EndLesson),
    ];
}

// ───────────────────────── Hub: server → client events ─────────────────────────

/// <summary>VideoUrl only to the host, only for phase 'video'.</summary>
public sealed record PhaseChanged(
    Phase Phase,
    DateTimeOffset? EndsAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VideoUrl = null);

public sealed record PlayerLeft(string PlayerId);

public sealed record AnswerCount(string RoundId, int Answered, int Players);

public sealed record ShopOpenedHost(DateTimeOffset EndsAt);

public sealed record ShopOpenedPlayer(IReadOnlyList<ShopItem> Items, DateTimeOffset EndsAt);

public sealed record EmojiBurst(Emoji Emoji, int Count);

/// <summary>The contract key is "paused"; a member can't share its record's name, hence IsPaused.</summary>
public sealed record Paused([property: JsonPropertyName("paused")] bool IsPaused);

/// <summary>Server-side expiry.</summary>
public sealed record ProbeClosed(string ProbeId);

public sealed record Locked(DateTimeOffset Until, LockReason Reason);

/// <summary>Events sent to the host connection (realtime.ts HostEvents). Method name = event name.</summary>
public interface IHostClient
{
    Task PlayerJoined(PlayerPublic p);
    Task PlayerLeft(PlayerLeft e);
    Task PlayerUpdated(PlayerPublic p);
    Task PhaseChanged(PhaseChanged e);
    Task RoundStartedHost(RoundStartedHost e);
    Task AnswerCount(AnswerCount e);
    Task RoundEndedHost(RoundEndedHost e);
    Task Leaderboard(Leaderboard e);
    Task ShopOpened(ShopOpenedHost e);
    Task ShopClosed();
    Task EmojiBurst(EmojiBurst e);
    Task RevealHost(RevealHost e);
    Task Paused(Paused e);
}

/// <summary>Events sent to player connections (realtime.ts PlayerEvents). Method name = event name.</summary>
public interface IPlayerClient
{
    Task PhaseChanged(PhaseChanged e);
    Task RoundStartedPlayer(RoundStartedPlayer e);
    Task RoundEndedPlayer(RoundEndedPlayer e);
    Task Leaderboard(Leaderboard e);
    Task ShopOpened(ShopOpenedPlayer e);
    Task ShopClosed();
    Task Inventory(Inventory e);
    Task Probe(Probe e);
    Task ProbeClosed(ProbeClosed e);
    Task AskRequest(AskRequest e);
    Task AskResolved(AskResolved e);
    Task Locked(Locked e);
    Task RevealPlayer(RevealPlayer e);
    Task Kicked();
    Task Paused(Paused e);
}

/// <summary>Event names, mirroring realtime.ts (HostEvents, PlayerEvents).</summary>
public static class HubEvents
{
    public static readonly IReadOnlyList<string> Host =
    [
        nameof(IHostClient.PlayerJoined), nameof(IHostClient.PlayerLeft), nameof(IHostClient.PlayerUpdated),
        nameof(IHostClient.PhaseChanged), nameof(IHostClient.RoundStartedHost), nameof(IHostClient.AnswerCount),
        nameof(IHostClient.RoundEndedHost), nameof(IHostClient.Leaderboard), nameof(IHostClient.ShopOpened),
        nameof(IHostClient.ShopClosed), nameof(IHostClient.EmojiBurst), nameof(IHostClient.RevealHost),
        nameof(IHostClient.Paused),
    ];

    public static readonly IReadOnlyList<string> Player =
    [
        nameof(IPlayerClient.PhaseChanged), nameof(IPlayerClient.RoundStartedPlayer),
        nameof(IPlayerClient.RoundEndedPlayer), nameof(IPlayerClient.Leaderboard), nameof(IPlayerClient.ShopOpened),
        nameof(IPlayerClient.ShopClosed), nameof(IPlayerClient.Inventory), nameof(IPlayerClient.Probe),
        nameof(IPlayerClient.ProbeClosed), nameof(IPlayerClient.AskRequest), nameof(IPlayerClient.AskResolved),
        nameof(IPlayerClient.Locked), nameof(IPlayerClient.RevealPlayer), nameof(IPlayerClient.Kicked),
        nameof(IPlayerClient.Paused),
    ];
}

// ───────────────────────── Omittable (`field?: T | null`) ─────────────────────────

/// <summary>A key with three states (realtime.ts <c>field?: T | null</c>): <c>default</c> = key omitted (the
/// property needs <c>[JsonIgnore(Condition = WhenWritingDefault)]</c>), <see cref="Omittable.Null{T}"/> = explicit
/// <c>null</c>, <see cref="Omittable.Of{T}"/> = a value. Reading: a missing key stays <c>default</c>; a present key
/// (also <c>null</c>) sets <see cref="IsPresent"/>.</summary>
[JsonConverter(typeof(OmittableConverterFactory))]
public readonly record struct Omittable<T>(bool IsPresent, T? Value) where T : class;

public static class Omittable
{
    public static Omittable<T> Of<T>(T value) where T : class => new(true, value ?? throw new ArgumentNullException(nameof(value)));

    public static Omittable<T> Null<T>() where T : class => new(true, null);
}

public sealed class OmittableConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Omittable<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);
        return (JsonConverter)Activator.CreateInstance(
            typeof(OmittableConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()[0]))!;
    }
}

internal sealed class OmittableConverter<T> : JsonConverter<Omittable<T>> where T : class
{
    public override bool HandleNull => true;

    public override Omittable<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null
            ? Omittable.Null<T>()
            : Omittable.Of(JsonSerializer.Deserialize<T>(ref reader, options) ?? throw new JsonException($"{typeof(T).Name} expected."));

    public override void Write(Utf8JsonWriter writer, Omittable<T> value, JsonSerializerOptions options)
    {
        if (value.Value is null)
            writer.WriteNullValue();
        else
            JsonSerializer.Serialize(writer, value.Value, options);
    }
}
