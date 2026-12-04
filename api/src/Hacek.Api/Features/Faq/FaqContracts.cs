// REST contract (openapi.yaml v1.1): FAQ.

namespace Hacek.Api.Features.Faq;

public enum FaqAudience { Teacher, Parent, Student }

public sealed record FaqItem
{
    public required string Id { get; init; }
    public required FaqAudience Audience { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
    public required int Order { get; init; }
}
