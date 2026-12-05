// Owner: reveal-report.

using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Hacek.Api.Features.Reports;

/// <summary>GET /api/rooms/{code}/report with X-Host-Token. 200 Report · 403 badToken · 404 notFound (no room) ·
/// 409 notFinished (phase before reveal). Resolves the room via RoomRegistry and sends GetReportCmd; the room
/// checks the token against its stored hash in constant time (RoomTokens.Matches). After EndLesson the room is
/// disposed and the registry serves the frozen class-aggregate report for Game:EndedLingerMinutes; then 404.</summary>
public sealed class GetReport : IEndpoint
{
    public const string HostTokenHeader = "X-Host-Token";

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/api/rooms/{code}/report", Handle);

    // [FromServices]: resolved per request, so mapping never depends on registration order at startup.
    internal static async Task<Results<Ok<Report>, ProblemHttpResult>> Handle(
        string code,
        [FromHeader(Name = HostTokenHeader)] string? hostToken,
        [FromServices] RoomRegistry registry,
        [FromServices] ICommandBus bus,
        CancellationToken ct)
    {
        var normalized = code.ToUpperInvariant();
        if (!RoomTokens.IsValidCode(normalized))
            return NotFound();

        // After EndLesson the room and all player data are gone; only the frozen class aggregate remains.
        if (registry.GetFrozenReport(normalized, hostToken ?? "", out var tokenOk) is { } frozen)
            return tokenOk ? TypedResults.Ok(frozen) : ProblemFor(HubErrorCode.BadToken);

        // Owned by another replica (also its frozen report): ask it (ARCHITECTURE.md "Multi-replica").
        var (remote, room) = await bus.QueryOrRestoreAsync<Report>(registry, normalized, HubCallCodec.ReportQuery, hostToken ?? "", ct);
        if (remote.Forwarded)
            return remote.Error is { } error ? ProblemFor(error) : TypedResults.Ok(remote.Value!);

        if (room is null)
            return NotFound();

        return await Execute(() => room.SendAsync(new GetReportCmd(hostToken ?? ""), ct));
    }

    /// <summary>Runs the room request and maps its rule violations to contract Problems.</summary>
    public static async Task<Results<Ok<Report>, ProblemHttpResult>> Execute(Func<Task<Report>> send)
    {
        ArgumentNullException.ThrowIfNull(send);
        try
        {
            return TypedResults.Ok(await send());
        }
        catch (GameException ex)
        {
            return ProblemFor(ex.Code);
        }
    }

    /// <summary>BadToken → 403 badToken · WrongPhase → 409 notFinished · room gone → 404 notFound · anything
    /// else (an unexpected failure inside the room) → 500 internal.</summary>
    public static ProblemHttpResult ProblemFor(HubErrorCode code) => code switch
    {
        HubErrorCode.BadToken =>
            Problems.Create(StatusCodes.Status403Forbidden, ProblemCodes.BadToken, "Invalid host token"),
        HubErrorCode.WrongPhase =>
            Problems.Create(StatusCodes.Status409Conflict, ProblemCodes.NotFinished, "Lesson not finished yet"),
        HubErrorCode.RoomEnded or HubErrorCode.RoomNotFound => NotFound(),
        _ => Problems.Create(StatusCodes.Status500InternalServerError, ProblemCodes.Internal, "Report unavailable"),
    };

    private static ProblemHttpResult NotFound() =>
        Problems.Create(StatusCodes.Status404NotFound, ProblemCodes.NotFound, "Room not found");
}
