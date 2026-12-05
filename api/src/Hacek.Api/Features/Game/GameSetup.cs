// Owner: integrator. DI + mapping for steps 3–6; Program.cs calls these two methods.

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Engine;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Infrastructure.Time;
using Hacek.Engine;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Features.Game;

public static class GameSetup
{
    /// <summary>
    /// Registers (singletons): GameOptions (section "Game"), ITimerFactory = SystemTimerFactory,
    /// IEngine = EngineSelector.Select(...), IRoomFactory = RoomFactory, IRoomOutputFactory = SignalRRoomOutputFactory,
    /// ConnectionMap, HubRateLimiter, ReactRateLimiter, RoomCreateLimiter, InMemorySnapshotStore, ISnapshotStore = ResilientSnapshotStore,
    /// the multi-replica services (AddHacekReplicas: RedisRoomLease, RedisCommandBus, fenced RedisSnapshotStore,
    /// graceful shutdown), the hub lifetime manager (Redis backplane when Redis:Backplane), RoomRegistry (+ as
    /// IRoomLifetime), and the hub error protocol (exact HubErrorCode messages). Call after AddHacekRealtime() and
    /// AddHacekRedis().
    /// Content (AddHacekContent) is registered separately.
    /// </summary>
    public static IServiceCollection AddHacekGame(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<GameOptions>()
            .BindConfiguration(GameOptions.Section)
            .Validate(o => o.RoundSeconds > 0 && o.DomainRoundSeconds > 0 && o.MaxPlayers > 0 && o.RoomTtlMinutes > 0,
                "Game timings and limits must be positive.")
            .ValidateOnStart();
        services.AddOptions<EngineOptions>().BindConfiguration(EngineOptions.Section);

        services.TryAddSingleton<IClock, SystemClock>();
        services.AddSingleton<ITimerFactory, SystemTimerFactory>();
        services.AddHacekLeanPriors();
        services.AddSingleton<IEngine>(sp => EngineSelector.Select(
            sp.GetRequiredService<IOptions<EngineOptions>>().Value,
            sp.GetRequiredService<ILoggerFactory>().CreateLogger("Hacek.Engine"),
            leanPriors: sp.GetRequiredService<Hacek.Engine.Lean.ILeanPriorSource>()));

        services.AddSingleton<ConnectionMap>();
        services.AddSingleton(_ => new HubRateLimiter());
        services.AddSingleton(_ => new ReactRateLimiter());
        services.AddSingleton<Rooms.RoomCreateLimiter>();
        services.AddSingleton<InMemorySnapshotStore>();
        services.AddSingleton<ISnapshotStore, ResilientSnapshotStore>();
        services.AddHacekReplicas();
        services.AddHacekBackplane<GameHub>();
        services.AddSingleton<IRoomOutputFactory, SignalRRoomOutputFactory>();
        services.AddSingleton<IRoomFactory, RoomFactory>();
        services.AddSingleton<RoomRegistry>();
        services.AddSingleton<IRoomLifetime>(sp => sp.GetRequiredService<RoomRegistry>());

        services.AddHacekHubErrors();
        return services;
    }

    /// <summary>app.MapGameHub&lt;GameHub&gt;().</summary>
    public static IEndpointRouteBuilder MapHacekGame(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapGameHub<GameHub>();
        return app;
    }
}
