namespace Hacek.Database.Entities;

/// <summary>
/// One finished lesson's anonymous class aggregate for the LEAN engine prior: class means only, each from ≥ 10 players,
/// rounded; the player count rounded to 10; the day only. No room code, no nicknames, no per-child values
/// (root CLAUDE.md hard rules 1 and 7, docs/decisions.md 2026-12-05).
/// </summary>
public sealed class EngineLessonAggregate
{
    public long Id { get; set; }
    public DateOnly Day { get; set; }
    public int Players { get; set; }
    /// <summary>JSON <c>{ "theta": (number|null)[6], "worldArm": (number|null)[36] }</c>.</summary>
    public required string Payload { get; set; }
}
