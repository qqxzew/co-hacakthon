namespace Hacek.Database.Entities;

/// <summary>A quiz scenario with its game metadata. JSON payloads are stored as raw jsonb strings so this
/// project stays free of API contract types; the API (de)serializes them with its own records.</summary>
public sealed class Scenario
{
    public required string Id { get; set; }
    public bool Approved { get; set; }
    public bool IsScam { get; set; }
    /// <summary>Contract <c>Trigger</c> (camelCase); null for legit scenarios.</summary>
    public string? Trigger { get; set; }
    /// <summary>Contract <c>World</c> (camelCase).</summary>
    public required string World { get; set; }
    public int Level { get; set; }
    /// <summary>Contract <c>RoundKind</c> values this scenario can be played as.</summary>
    public string[] Kinds { get; set; } = [];
    public string[] FlagZoneIds { get; set; } = [];
    /// <summary>jsonb: <c>Option[]</c>.</summary>
    public string Options { get; set; } = "[]";
    public string? CorrectOptionId { get; set; }
    /// <summary>jsonb: per-zone explanation shown after the round.</summary>
    public string Breakdown { get; set; } = "{}";
    /// <summary>jsonb: the contract <c>Scenario</c> itself.</summary>
    public required string Content { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
