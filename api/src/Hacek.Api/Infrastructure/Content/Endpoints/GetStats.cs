// Owner: content.

using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Infrastructure.Content.Endpoints;

/// <summary>GET /api/stats: approved stats in content order.</summary>
public sealed class GetStats : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/stats", Handle).WithTags("Content");

    internal static async Task<IResult> Handle([FromServices] IContentCatalog content, CancellationToken ct)
    {
        var snapshot = await content.GetAsync(ct);
        List<Stat> list = [.. snapshot.Stats.Select(s => new Stat { Id = s.Id, Value = s.Value, Label = s.Label, SourceUrl = s.SourceUrl })];
        return TypedResults.Ok(list);
    }
}
