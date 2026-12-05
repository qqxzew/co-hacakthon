// Owner: content.

using Hacek.Api.Features.Articles;
using Hacek.Api.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

/// <summary>GET /api/articles?world: approved articles as ArticleSummary, in slug order.</summary>
public sealed class ListArticles : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/articles", Handle).WithTags("Content");

    internal static async Task<IResult> Handle(string? world, [FromServices] IContentCatalog content, CancellationToken ct)
    {
        if (!ContentQuery.TryParse<World>(world, out var filter))
            return ContentQuery.Invalid("world", "Neznámý svět.");

        var snapshot = await content.GetAsync(ct);
        // New ArticleSummary instances: the runtime type is serialized, a full Article would leak its body.
        List<ArticleSummary> list = [.. snapshot.Articles
            .Where(a => filter is null || a.World == filter)
            .OrderBy(a => a.Slug, StringComparer.Ordinal)
            .Select(a => new ArticleSummary { Slug = a.Slug, World = a.World, Title = a.Title, Lead = a.Lead, Trick = a.Trick })];
        return TypedResults.Ok(list);
    }
}
