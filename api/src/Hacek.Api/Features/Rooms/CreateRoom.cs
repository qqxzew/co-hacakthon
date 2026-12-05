// Owner: rooms-hub.

using System.Threading.RateLimiting;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Features.Rooms;

/// <summary>POST /api/rooms (body CreateRoom) → 201 RoomCreated. 400 invalid (grade/quizMinutes ranges),
/// 400 dpaRequired (dpaAccepted false), 429 rateLimited (too many creations from one client address),
/// 503 unavailable (Game:MaxRooms live rooms). Calls RoomRegistry.CreateAsync. (The record CreateRoom is the body.)</summary>
public sealed class CreateRoomEndpoint : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/api/rooms", Handle);

    // [FromServices]: explicit, so route inference never mistakes the registry for a second body.
    internal static async Task<Results<Created<RoomCreated>, ProblemHttpResult>> Handle(
        CreateRoom body, HttpContext http, [FromServices] RoomRegistry registry, [FromServices] RoomCreateLimiter limiter,
        CancellationToken ct)
    {
        // The validation filter (DataAnnotations) normally rejects these first; kept for direct calls.
        if (body.Grade is < 7 or > 9 || body.QuizMinutes is < 10 or > 25)
            return Problems.Create(StatusCodes.Status400BadRequest, ProblemCodes.Invalid, "Neplatné nastavení hodiny.");
        if (!body.DpaAccepted)
            return Problems.Create(StatusCodes.Status400BadRequest, ProblemCodes.DpaRequired,
                "Před spuštěním hry je potřeba potvrdit zpracování údajů.");
        if (!limiter.TryAcquire(http.Connection.RemoteIpAddress?.ToString()))
            return Problems.Create(StatusCodes.Status429TooManyRequests, ProblemCodes.RateLimited,
                "Příliš mnoho nových hodin. Zkus to za chvíli.");

        try
        {
            var created = await registry.CreateAsync(body, ct);
            return TypedResults.Created($"/api/rooms/{created.Code}", created);
        }
        catch (RoomLimitException)
        {
            return Problems.Create(StatusCodes.Status503ServiceUnavailable, ProblemCodes.Unavailable,
                "Server je teď plný. Zkus to za chvíli.");
        }
    }
}

/// <summary>Per client address token bucket for POST /api/rooms (Game:RoomCreatesPerMinute, 0 = off). Addresses
/// live only in this process's memory (idle buckets are dropped by the limiter) and are never logged.</summary>
public sealed class RoomCreateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string>? _limiter;

    public RoomCreateLimiter(IOptions<GameOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var perMinute = options.Value.RoomCreatesPerMinute;
        if (perMinute <= 0)
            return;
        _limiter = PartitionedRateLimiter.Create<string, string>(address => RateLimitPartition.GetTokenBucketLimiter(address,
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = perMinute,
                TokensPerPeriod = perMinute,
                ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }), StringComparer.Ordinal);
    }

    public bool TryAcquire(string? clientAddress)
    {
        if (_limiter is null)
            return true;
        using var lease = _limiter.AttemptAcquire(clientAddress ?? "local");
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter?.Dispose();
}
