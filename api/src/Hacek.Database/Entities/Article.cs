namespace Hacek.Database.Entities;

/// <summary>A portal article (contract <c>ArticleRecord</c>).</summary>
public sealed class Article
{
    public required string Slug { get; set; }
    public bool Approved { get; set; }
    public required string World { get; set; }
    /// <summary>Contract <c>Trigger</c>.</summary>
    public required string Trick { get; set; }
    public required string Title { get; set; }
    public required string Lead { get; set; }
    /// <summary>jsonb: the contract <c>Scenario</c> used as the example.</summary>
    public required string Example { get; set; }
    public string[] FlagZoneIds { get; set; } = [];
    public string[] WhyItWorks { get; set; } = [];
    public string[] WhatToDo { get; set; } = [];
    /// <summary>jsonb: <c>{ text, sourceUrl }</c> or <c>null</c>.</summary>
    public string RealCase { get; set; } = "null";
    public DateTimeOffset UpdatedAt { get; set; }
}
