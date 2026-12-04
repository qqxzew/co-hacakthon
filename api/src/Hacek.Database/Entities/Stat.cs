namespace Hacek.Database.Entities;

/// <summary>A sourced statistic shown on the portal (contract <c>StatRecord</c>).</summary>
public sealed class Stat
{
    public required string Id { get; set; }
    public bool Approved { get; set; }
    public required string Value { get; set; }
    public required string Label { get; set; }
    public required string SourceUrl { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
