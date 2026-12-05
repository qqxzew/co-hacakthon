// Owner: rooms-hub.

using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Features.Rooms;

/// <summary>GET /api/rooms/{code} → 200 RoomInfo (via GetRoomInfoCmd) · 404 notFound (unknown, malformed or
/// ended-and-disposed code).</summary>
public sealed class GetRoomEndpoint : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/rooms/{code}", Handle);

    internal static async Task<Results<Ok<RoomInfo>, ProblemHttpResult>> Handle(
        string code, [FromServices] RoomRegistry registry, [FromServices] ICommandBus bus, CancellationToken ct)
    {
        var normalized = HubValidation.NormalizeCode(code);
        if (normalized is null)
            return NotFound();
        // Owned by another replica: ask it (ARCHITECTURE.md "Multi-replica").
        var (remote, room) = await bus.QueryOrRestoreAsync<RoomInfo>(registry, normalized, HubCallCodec.RoomInfoQuery, null, ct);
        if (remote.Forwarded)
            return remote.Value is { } info ? TypedResults.Ok(info) : NotFound();
        if (room is null)
            return NotFound();

        try
        {
            return TypedResults.Ok(await room.SendAsync(new GetRoomInfoCmd(), ct));
        }
        catch (GameException)
        {
            // The room closed between lookup and reply ('roomEnded').
            return NotFound();
        }
    }

    private static ProblemHttpResult NotFound() =>
        Problems.Create(StatusCodes.Status404NotFound, ProblemCodes.NotFound, "Hra s tímto kódem neexistuje.");
}
