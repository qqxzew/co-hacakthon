// Owner: content.

using Hacek.Api.Features.Faq;
using Hacek.Api.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

/// <summary>GET /api/faq?audience: approved FAQ items sorted by audience (teacher, parent, student), then order.</summary>
public sealed class ListFaq : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/faq", Handle).WithTags("Content");

    internal static async Task<IResult> Handle(string? audience, [FromServices] IContentCatalog content, CancellationToken ct)
    {
        if (!ContentQuery.TryParse<FaqAudience>(audience, out var filter))
            return ContentQuery.Invalid("audience", "Neznámé publikum.");

        var snapshot = await content.GetAsync(ct);
        List<FaqItem> list = [.. snapshot.Faq
            .Where(f => filter is null || f.Audience == filter)
            .OrderBy(f => f.Audience)
            .ThenBy(f => f.Order)
            .ThenBy(f => f.Id, StringComparer.Ordinal)];
        return TypedResults.Ok(list);
    }
}
