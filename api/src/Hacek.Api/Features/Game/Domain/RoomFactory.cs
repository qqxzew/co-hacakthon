// Owner: integrator.

using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Time;
using Hacek.Engine;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Builds Room actors with their collaborators. The registry passes itself as lifetime (avoids a DI cycle).</summary>
public interface IRoomFactory
{
    /// <summary>A not-yet-started room over <paramref name="state"/> (fresh or restored).</summary>
    Room Create(RoomState state, ContentSnapshot content, IRoomLifetime lifetime);
}

public sealed class RoomFactory(
    IClock clock,
    ITimerFactory timers,
    IRoomOutputFactory outputs,
    ISnapshotStore snapshots,
    IEngine engine,
    IOptions<GameOptions> options,
    ILoggerFactory loggers) : IRoomFactory
{
    public Room Create(RoomState state, ContentSnapshot content, IRoomLifetime lifetime) =>
        new(state, new RoomDeps(clock, timers, outputs.For(state.Code), snapshots, engine, content, options.Value,
            lifetime, loggers.CreateLogger<Room>()));
}
