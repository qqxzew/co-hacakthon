// REST contract (openapi.yaml): admin content (server-to-server only).

using System.ComponentModel.DataAnnotations;
using Hacek.Api.Infrastructure.Contracts;

namespace Hacek.Api.Features.Admin;

public record ScenarioInput
{
    /// <summary>Must equal Scenario.ScenarioId.</summary>
    public required string Id { get; init; }
    /// <summary>False = legit message; then Trigger is null and FlagZoneIds is empty.</summary>
    public required bool IsScam { get; init; }
    public required Trigger? Trigger { get; init; }
    public required World World { get; init; }
    /// <summary>1, 2 or 3.</summary>
    [Range(1, 3)]
    public required int Level { get; init; }
    /// <summary>Round kinds this scenario can be played as: at least one, never domain (ScenarioKind has none).</summary>
    [MinLength(1)]
    public required IReadOnlyList<ScenarioKind> Kinds { get; init; }
    public required IReadOnlyList<string> FlagZoneIds { get; init; }
    /// <summary>Replies (liveChat) / options (bet, team).</summary>
    public required IReadOnlyList<Option>? Options { get; init; }
    public required string? CorrectOptionId { get; init; }
    public required Breakdown? Breakdown { get; init; }
    public required Scenario Scenario { get; init; }
}

public sealed record ScenarioRecord : ScenarioInput
{
    public required bool Approved { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record Approval(bool Approved);
