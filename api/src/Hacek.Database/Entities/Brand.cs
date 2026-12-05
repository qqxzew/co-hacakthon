namespace Hacek.Database.Entities;

/// <summary>A fake parody brand (content/brands.json). Real brand names never go here.</summary>
public sealed class Brand
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    /// <summary>A generic description of what it parodies, never the real name.</summary>
    public required string ParodyOf { get; set; }
    public required string Domain { get; set; }
    public string[] FakeDomains { get; set; } = [];
    public string? Currency { get; set; }
    public string? Premium { get; set; }
}
