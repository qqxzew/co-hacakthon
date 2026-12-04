// REST contract (openapi.yaml): AI check.

using System.Text.Json.Serialization;

namespace Hacek.Api.Features.Check;

/// <summary>Superset of Trigger; needs its own label map.</summary>
public enum CheckTrick { Urgency, Reward, Authority, LossFear, Friend, Crowd, Link, CodeRequest, OffPlatform, Other }

public enum CheckAskRole { User, Assistant }

public enum CheckAskError { AiUnavailable, RateLimited }

/// <summary>Quote: exact text from the message.</summary>
public sealed record CheckFinding(string Quote, CheckTrick Trick, string Explanation, string HowToVerify, string? ArticleSlug);

/// <summary>Never says "safe". NoneFound → "Nic jsem nenašel, ale ověř si to jinou cestou."</summary>
public sealed record CheckResult(
    string CheckId,
    IReadOnlyList<CheckFinding> Findings,
    bool NoneFound,
    bool HelpAlert,
    string ExtractedText,
    string Disclaimer);

/// <summary>Content: at most 1000 chars.</summary>
public sealed record CheckAskMessage(CheckAskRole Role, string Content);

/// <summary>Messages: 1..10.</summary>
public sealed record CheckAskRequest(CheckResult Context, IReadOnlyList<CheckAskMessage> Messages);

/// <summary>One SSE `data:` line. Sources and Error only with Done = true.</summary>
public sealed record CheckAskChunk(
    string Delta,
    bool Done,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Sources = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CheckAskError? Error = null);
