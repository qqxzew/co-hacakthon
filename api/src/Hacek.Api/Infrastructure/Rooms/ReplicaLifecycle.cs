// Owner: rooms-hub (multi-replica). ARCHITECTURE.md "Multi-replica".

using Hacek.Api.Infrastructure.Realtime;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// Starts the lease renew loop and the command bus with the host, and runs the graceful shutdown (SIGTERM →
/// <see cref="IHostedLifecycleService.StoppingAsync"/>, before Kestrel stops), bounded by <see cref="ShutdownBudget"/>
/// inside HostOptions.ShutdownTimeout (25 s):
/// <list type="number">
/// <item>stop accepting forwarded calls and stop renewing leases;</item>
/// <item>close every hub connection of this replica (clients reconnect to another replica and join again);</item>
/// <item>dispose every room: its loop stops and the latest state is written to <c>room:{code}:state</c>;</item>
/// <item>release the leases and announce the codes on <c>hacek:handoff</c>: another replica restores each room
/// from its snapshot (at once, or on the first command for it).</item>
/// </list>
/// A lease lost while running (another replica took the room during a Redis partition) evicts the local room and
/// closes its local connections, so their clients rejoin through the new owner.
/// </summary>
public sealed class ReplicaLifecycle(
    RoomRegistry registry,
    IRoomLease lease,
    ICommandBus bus,
    LiveConnections live,
    ConnectionMap connections,
    ILogger<ReplicaLifecycle> logger) : IHostedLifecycleService
{
    /// <summary>Most of HostOptions.ShutdownTimeout; the rest is Kestrel's own stop.</summary>
    public static readonly TimeSpan ShutdownBudget = TimeSpan.FromSeconds(15);

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        lease.Lost += OnLeaseLost;
        if (lease is RedisRoomLease redisLease)
            redisLease.StartRenewing();
        if (bus is RedisCommandBus redisBus)
        {
            redisBus.Handoff += OnHandoff;
            await redisBus.StartAsync().ConfigureAwait(false);
        }
        logger.LogInformation("Replica {Replica} started", lease.ReplicaId);
    }

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => ShutdownAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>The shutdown sequence (also called directly by tests).</summary>
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(ShutdownBudget);
        var redisBus = bus as RedisCommandBus;
        redisBus?.StopAccepting();
        lease.StopRenewing();
        var closed = live.AbortAll();
        try
        {
            var released = await registry.ShutdownAsync(budget.Token).ConfigureAwait(false);
            if (redisBus is not null)
                await redisBus.AnnounceHandoffAsync(released, budget.Token).ConfigureAwait(false);
            logger.LogInformation("Replica {Replica} stopped: {Connections} connections closed, {Rooms} rooms handed off",
                lease.ReplicaId, closed, released.Count);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Replica {Replica}: shutdown budget exceeded; remaining leases expire after their TTL", lease.ReplicaId);
        }
    }

    private void OnLeaseLost(string code)
    {
        if (!registry.Evict(code))
            return;
        foreach (var (connectionId, _) in connections.RemoveRoom(code))
            live.Abort(connectionId);
    }

    private void OnHandoff(string code)
    {
        if (registry.IsStopping || registry.TryGet(code) is not null)
            return;
        _ = Task.Run(async () =>
        {
            try
            {
                // Every replica tries; the lease lets exactly one restore it.
                await registry.GetOrRestoreAsync(code, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning("Room {Code}: handoff restore failed ({ErrorType})", code, ex.GetType().Name);
            }
        });
    }
}
