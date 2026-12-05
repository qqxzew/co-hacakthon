// REST contract (openapi.yaml): stats.

namespace Hacek.Api.Features.Stats;

public record Stat
{
    public required string Id { get; init; }
    public required string Value { get; init; }
    public required string Label { get; init; }
    public required string SourceUrl { get; init; }
}

public sealed record StatRecord : Stat
{
    public required bool Approved { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
}
