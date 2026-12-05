using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Health;
using Hacek.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Hacek.Api.Features.Health;

/// <summary>GET /api/health/ready: 200 only if Postgres and Redis are reachable and migrations (if enabled)
/// are applied, else a 503 Problem.</summary>
public sealed class GetReadiness : IEndpoint
{
    public sealed record Response(string Status);

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/health/ready", Handle);

    /// <remarks>The endpoint is public (ingress routes all of /api here), so the response doesn't name the
    /// backing services; the names go to the log instead (they are not personal data).</remarks>
    internal static async Task<Results<Ok<Response>, ProblemHttpResult>> Handle(
        ReadinessProbe probe, ILogger<GetReadiness> logger, CancellationToken ct)
    {
        var unreachable = await probe.UnreachableAsync(ct);
        if (unreachable.Count == 0)
            return TypedResults.Ok(new Response("ready"));

        logger.LogWarning("Not ready, unreachable: {Dependencies}", string.Join(", ", unreachable));
        return Problems.Create(StatusCodes.Status503ServiceUnavailable, ProblemCodes.Unavailable, "Not ready");
    }
}
