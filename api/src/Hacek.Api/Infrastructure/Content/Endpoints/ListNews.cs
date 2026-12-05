// Owner: content.

using Hacek.Api.Features.News;
using Hacek.Api.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

/// <summary>GET /api/news?limit (1–50, default 20): approved news, newest first (ties by id).</summary>
public sealed class ListNews : IEndpoint
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/news", Handle).WithTags("Content");

    internal static async Task<IResult> Handle(string? limit, [FromServices] IContentCatalog content, CancellationToken ct)
    {
        var take = DefaultLimit;
        if (limit is not null && (!int.TryParse(limit, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out take)
                                  || take is < 1 or > MaxLimit))
            return ContentQuery.Invalid("limit", $"Parametr limit musí být celé číslo 1 až {MaxLimit}.");

        var snapshot = await content.GetAsync(ct);
        List<NewsItem> list = [.. snapshot.News
            .OrderByDescending(n => n.PublishedAt)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .Take(take)];
        return TypedResults.Ok(list);
    }
}
