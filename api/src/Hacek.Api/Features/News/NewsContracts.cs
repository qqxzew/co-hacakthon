// REST contract (openapi.yaml v1.1): news.

namespace Hacek.Api.Features.News;

/// <summary>A real Czech scam warning with its official source. PublishedAt is the source page date.</summary>
public sealed record NewsItem
{
    public required string Id { get; init; }
    public required DateOnly PublishedAt { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required World? World { get; init; }
    public required Trigger? Trick { get; init; }
    public required string SourceUrl { get; init; }
    public required string SourceName { get; init; }
}
