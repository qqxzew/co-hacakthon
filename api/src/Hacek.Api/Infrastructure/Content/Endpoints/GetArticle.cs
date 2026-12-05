// Owner: content.

using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

/// <summary>GET /api/articles/{slug}: one approved article, 404 notFound otherwise.</summary>
public sealed class GetArticle : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/articles/{slug}", Handle).WithTags("Content");

    internal static async Task<IResult> Handle(string slug, [FromServices] IContentCatalog content, CancellationToken ct)
    {
        var snapshot = await content.GetAsync(ct);
        var article = snapshot.Articles.FirstOrDefault(a => string.Equals(a.Slug, slug, StringComparison.Ordinal));
        return article is null
            ? Problems.Create(StatusCodes.Status404NotFound, ProblemCodes.NotFound, "Článek neexistuje.")
            : TypedResults.Ok(article);
    }
}
