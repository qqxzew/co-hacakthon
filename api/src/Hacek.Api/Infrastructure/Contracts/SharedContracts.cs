// Contract types used by more than one feature (realtime.ts + openapi.yaml "Shared types"):
// Game, Rooms, Reports, Articles and Admin all reference them, so they live here instead of in
// one slice. Names and JSON shape match the contract exactly (rules: Features/Game/Contracts.cs).
// No ASP.NET references: the game domain uses these too.

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Hacek.Api.Infrastructure.Contracts;

public enum Phase { Lobby, Video, Quiz, Reveal, Warm, Ended }

public enum Trigger { Urgency, Reward, Authority, LossFear, Friend, Crowd }

public enum World { Gaming, Marketplace, Social, Family, EasyMoney, Sms }

/// <summary>
/// openapi.yaml <c>ScenarioInput.kinds</c>: the round kinds a scenario can be played as. Same wire names
/// as the game's <c>RoundKind</c> minus <c>domain</c> (domain rounds are built from brands.json, not
/// from scenarios), so an admin can't store a scenario as a domain round.
/// </summary>
public enum ScenarioKind { TapFlag, LiveChat, Var, Blitz, Bet, Team }

public enum ZoneKind { Text, Link, Button, Image }

public enum ItemFrom { Them, Me, System }

public enum ScenarioChannel { Chat, Sms, Email, Web, Notification }

// ───────────────────────── Scenario content ─────────────────────────

/// <summary>One tappable/visible piece of text. Flags are never sent during a round.</summary>
public sealed record Zone(
    string ZoneId,
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ZoneKind? Kind = null);

public sealed record ScenarioItem(
    string ItemId,
    ItemFrom From,
    IReadOnlyList<Zone> Parts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? DelayMs = null);

public sealed record ScenarioSender(
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Handle = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Verified = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? LooksLikeClassmate = null);

public sealed record Scenario(
    string ScenarioId,
    World World,
    ScenarioChannel Channel,
    ScenarioSender Sender,
    IReadOnlyList<ScenarioItem> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Brand = null);

public sealed record Option(string OptionId, string Text);

/// <summary>Czech, at most 3 short lines.</summary>
public sealed record Breakdown(Trigger Trick, [property: MaxLength(3)] IReadOnlyList<string> Lines);
