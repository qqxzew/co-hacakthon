// Owner: rooms-hub (multi-replica). ARCHITECTURE.md "Multi-replica".

using Hacek.Api.Infrastructure.Realtime;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Rooms;

public static class ReplicaSetup
{
    /// <summary>HostOptions.ShutdownTimeout: inside the pod's terminationGracePeriodSeconds (30 s, minus preStop 5 s).</summary>
    public static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(25);

    /// <summary>
    /// Room ownership across replicas: ReplicaIdentity (POD_NAME), IRoomLease = RedisRoomLease, ICommandBus =
    /// RedisCommandBus, IRemoteRoomHandler = RemoteRoomCalls, a fenced RedisSnapshotStore, LiveConnections, the
    /// ReplicaLifecycle hosted service (renewals, bus, graceful shutdown) and HostOptions.ShutdownTimeout = 25 s.
    /// Needs AddHacekRedis(). With Redis down everything degrades to the single-replica behaviour.
    /// </summary>
    public static IServiceCollection AddHacekReplicas(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ReplicaIdentity>();
        services.TryAddSingleton<LiveConnections>();
        services.AddSingleton(sp => new RedisSnapshotStore(
            sp.GetRequiredService<IConnectionMultiplexer>(), sp.GetRequiredService<ReplicaIdentity>().Id));
        services.AddSingleton(sp => new RedisRoomLease(
            sp.GetRequiredService<IConnectionMultiplexer>(),
            sp.GetRequiredService<ReplicaIdentity>(),
            sp.GetRequiredService<ILogger<RedisRoomLease>>()));
        services.AddSingleton<IRoomLease>(sp => sp.GetRequiredService<RedisRoomLease>());
        services.AddSingleton(sp => new RedisCommandBus(
            sp.GetRequiredService<IConnectionMultiplexer>(),
            sp.GetRequiredService<IRoomLease>(),
            sp,
            sp.GetRequiredService<ILogger<RedisCommandBus>>()));
        services.AddSingleton<ICommandBus>(sp => sp.GetRequiredService<RedisCommandBus>());
        services.AddSingleton<RemoteRoomCalls>();
        services.AddSingleton<IRemoteRoomHandler>(sp => sp.GetRequiredService<RemoteRoomCalls>());
        services.AddHostedService<ReplicaLifecycle>();
        services.Configure<HostOptions>(o => o.ShutdownTimeout = ShutdownTimeout);
        return services;
    }
}
