// REST contract (openapi.yaml): class aggregate report.

using Hacek.Api.Infrastructure.Contracts;

namespace Hacek.Api.Features.Reports;

/// <summary>Share: fraction of players who fell for this trigger at least once, rounded to 0.1; null when fewer than 10 players (<see cref="Shares.Of"/>).</summary>
public sealed record ReportTrigger(Trigger Trigger, string Label, int Rank, double? Share);

/// <summary>Action: Czech label, e.g. "Dali kód z SMS". Share rounded to 0.1; null when fewer than 10 players (<see cref="Shares.Of"/>).</summary>
public sealed record ReportAction(string Action, int Rank, double? Share);

/// <summary>NumbersShown is false when fewer than 10 players; every share is then null. EndedAt (v1.3): when the
/// lesson ended (RoomState.EndedAt); before EndLesson (reveal/warm) the time the report was built.</summary>
public sealed record Report(
    int PlayerCount,
    bool NumbersShown,
    IReadOnlyList<ReportTrigger> Triggers,
    IReadOnlyList<ReportAction> TopActions,
    string Recommendation,
    bool HelpRequested,
    DateTimeOffset EndedAt);
