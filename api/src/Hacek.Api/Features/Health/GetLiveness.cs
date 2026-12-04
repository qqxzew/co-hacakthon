using Hacek.Api.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Hacek.Api.Features.Health;

/// <summary>GET /api/health: liveness. Always 200, touches no dependency.</summary>
public sealed class GetLiveness : IEndpoint
{
    public sealed record Response(string Status);

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/health", Handle);

    internal static Ok<Response> Handle() => TypedResults.Ok(new Response("ok"));
}
