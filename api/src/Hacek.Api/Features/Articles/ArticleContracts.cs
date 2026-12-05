// REST contract (openapi.yaml): articles. ArticleInput = ArticleSummary + body,
// Article = ArticleInput + updatedAt, ArticleRecord = Article + approved (admin).

using Hacek.Api.Infrastructure.Contracts;

namespace Hacek.Api.Features.Articles;

public record ArticleSummary
{
    /// <summary>Pattern ^[a-z0-9-]+$.</summary>
    public required string Slug { get; init; }
    public required World World { get; init; }
    public required string Title { get; init; }
    public required string Lead { get; init; }
    public required Trigger Trick { get; init; }
}

public sealed record RealCase(string Text, string SourceUrl);

public record ArticleInput : ArticleSummary
{
    public required Scenario Example { get; init; }
    /// <summary>Every id must exist in Example.</summary>
    public required IReadOnlyList<string> FlagZoneIds { get; init; }
    public required IReadOnlyList<string> WhyItWorks { get; init; }
    public required IReadOnlyList<string> WhatToDo { get; init; }
    public required RealCase? RealCase { get; init; }
}

public record Article : ArticleInput
{
    public required DateTimeOffset UpdatedAt { get; init; }
}

public sealed record ArticleRecord : Article
{
    public required bool Approved { get; init; }
}
