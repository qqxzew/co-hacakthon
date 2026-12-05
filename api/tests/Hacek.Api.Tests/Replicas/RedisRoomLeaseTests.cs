using Hacek.Api.Infrastructure.Rooms;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace Hacek.Api.Tests.Replicas;

/// <summary>RedisRoomLease against the local Redis (each test returns early when it is not reachable), plus the
/// Redis-down fallback (closed port, always runs).</summary>
public sealed class RedisRoomLeaseTests
{
    private static RedisRoomLease Lease(IConnectionMultiplexer redis, string id) =>
        new(redis, new ReplicaIdentity(id), NullLogger<RedisRoomLease>.Instance);

    [Fact]
    public async Task Lease_is_exclusive_until_released()
    {
        await using var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return;
        var code = LocalRedis.NewCode();
        await using var a = Lease(redis, "test-a-" + code);
        await using var b = Lease(redis, "test-b-" + code);
        try
        {
            Assert.True(await a.TryAcquireAsync(code, CancellationToken.None));
            Assert.True(await a.TryAcquireAsync(code, CancellationToken.None)); // re-acquire = extend
            Assert.False(await b.TryAcquireAsync(code, CancellationToken.None));
            Assert.True(a.Holds(code));
            Assert.False(b.Holds(code));
            Assert.Equal(a.ReplicaId, await b.GetOwnerAsync(code, CancellationToken.None));
            var ttl = await redis.GetDatabase().KeyTimeToLiveAsync(RoomKeys.Owner(code));
            Assert.InRange(ttl!.Value, TimeSpan.FromSeconds(10), RedisRoomLease.DefaultTtl);

            // Release by a non-owner is a no-op (compare-and-delete).
            await b.ReleaseAsync(code, CancellationToken.None);
            Assert.Equal(a.ReplicaId, await b.GetOwnerAsync(code, CancellationToken.None));

            await a.ReleaseAsync(code, CancellationToken.None);
            Assert.False(a.Holds(code));
            Assert.Null(await b.GetOwnerAsync(code, CancellationToken.None));
            Assert.True(await b.TryAcquireAsync(code, CancellationToken.None));
            Assert.Equal(b.ReplicaId, await a.GetOwnerAsync(code, CancellationToken.None));
        }
        finally
        {
            await redis.GetDatabase().KeyDeleteAsync(RoomKeys.Owner(code));
        }
    }

    [Fact]
    public async Task Renew_extends_retakes_a_vanished_key_and_reports_a_lease_taken_by_another_replica()
    {
        await using var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return;
        var code = LocalRedis.NewCode();
        var db = redis.GetDatabase();
        await using var a = new RedisRoomLease(redis, new ReplicaIdentity("test-a-" + code), NullLogger<RedisRoomLease>.Instance,
            ttl: TimeSpan.FromSeconds(3));
        var lost = new List<string>();
        a.Lost += lost.Add;
        try
        {
            Assert.True(await a.TryAcquireAsync(code, CancellationToken.None));
            await db.KeyExpireAsync(RoomKeys.Owner(code), TimeSpan.FromSeconds(1));
            await a.RenewAllAsync(CancellationToken.None);
            Assert.True((await db.KeyTimeToLiveAsync(RoomKeys.Owner(code)))!.Value > TimeSpan.FromSeconds(2));

            // Redis lost the key (restart / outage longer than the TTL): the renew takes it again.
            await db.KeyDeleteAsync(RoomKeys.Owner(code));
            await a.RenewAllAsync(CancellationToken.None);
            Assert.Equal(a.ReplicaId, (string?)await db.StringGetAsync(RoomKeys.Owner(code)));
            Assert.Empty(lost);

            // Another replica owns it now (it expired during a partition and was taken): lost, no longer held.
            await db.StringSetAsync(RoomKeys.Owner(code), "test-other");
            await a.RenewAllAsync(CancellationToken.None);
            Assert.Equal([code], lost);
            Assert.False(a.Holds(code));
            Assert.Equal("test-other", (string?)await db.StringGetAsync(RoomKeys.Owner(code)));
        }
        finally
        {
            await db.KeyDeleteAsync(RoomKeys.Owner(code));
        }
    }

    [Fact]
    public async Task Renew_loop_keeps_a_short_lease_alive()
    {
        await using var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return;
        var code = LocalRedis.NewCode();
        await using var a = new RedisRoomLease(redis, new ReplicaIdentity("test-a-" + code), NullLogger<RedisRoomLease>.Instance,
            ttl: TimeSpan.FromMilliseconds(600), renewEvery: TimeSpan.FromMilliseconds(150));
        await using var b = Lease(redis, "test-b-" + code);
        try
        {
            Assert.True(await a.TryAcquireAsync(code, CancellationToken.None));
            a.StartRenewing();
            await Task.Delay(1500);
            Assert.False(await b.TryAcquireAsync(code, CancellationToken.None));

            // Stopped renewing (shutdown without release): the lease expires and another replica takes it.
            a.StopRenewing();
            await Task.Delay(900);
            Assert.True(await b.TryAcquireAsync(code, CancellationToken.None));
        }
        finally
        {
            await redis.GetDatabase().KeyDeleteAsync(RoomKeys.Owner(code));
        }
    }

    [Fact]
    public async Task Ended_marker_is_visible_to_every_replica_until_it_expires()
    {
        await using var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return;
        var code = LocalRedis.NewCode();
        await using var a = Lease(redis, "test-a-" + code);
        await using var b = Lease(redis, "test-b-" + code);
        try
        {
            Assert.Null(await b.EndedForAsync(code, CancellationToken.None));
            await a.MarkEndedAsync(code, DateTimeOffset.UtcNow.AddMinutes(5), CancellationToken.None);
            var left = await b.EndedForAsync(code, CancellationToken.None);
            Assert.NotNull(left);
            Assert.InRange(left.Value, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));
        }
        finally
        {
            await redis.GetDatabase().KeyDeleteAsync(RoomKeys.Ended(code));
        }
    }

    [Fact]
    public async Task Fenced_snapshot_writes_only_while_this_replica_owns_the_room()
    {
        await using var redis = await LocalRedis.TryConnectAsync();
        if (redis is null)
            return;
        var code = LocalRedis.NewCode();
        var db = redis.GetDatabase();
        var mine = new RedisSnapshotStore(redis, "test-a-" + code);
        try
        {
            // Unowned: allowed (room creation writes before or right after taking the lease).
            await mine.SaveAsync(code, [1], DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None);
            await db.StringSetAsync(RoomKeys.Owner(code), "test-a-" + code);
            await mine.SaveAsync(code, [2], DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None);
            Assert.Equal(new byte[] { 2 }, (byte[]?)await db.StringGetAsync(RoomKeys.State(code)));
            var ttl = await db.KeyTimeToLiveAsync(RoomKeys.State(code));
            Assert.InRange(ttl!.Value, TimeSpan.FromSeconds(50), TimeSpan.FromMinutes(1));

            await db.StringSetAsync(RoomKeys.Owner(code), "test-other");
            await Assert.ThrowsAsync<SnapshotFencedException>(() =>
                mine.SaveAsync(code, [3], DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None));
            Assert.Equal(new byte[] { 2 }, (byte[]?)await db.StringGetAsync(RoomKeys.State(code)));

            // Delete leaves the lease alone (the lease releases itself).
            await mine.DeleteAsync(code, CancellationToken.None);
            Assert.False(await db.KeyExistsAsync(RoomKeys.State(code)));
            Assert.True(await db.KeyExistsAsync(RoomKeys.Owner(code)));
        }
        finally
        {
            await db.KeyDeleteAsync([RoomKeys.Owner(code), RoomKeys.State(code)]);
        }
    }

    [Fact]
    public async Task Redis_down_falls_back_to_single_replica_ownership()
    {
        var options = ConfigurationOptions.Parse("127.0.0.1:1,connectTimeout=200,connectRetry=0");
        options.AbortOnConnectFail = false;
        await using var redis = await ConnectionMultiplexer.ConnectAsync(options);
        await using var lease = Lease(redis, "test-down");

        Assert.True(await lease.TryAcquireAsync("K7M2QX", CancellationToken.None));
        Assert.True(lease.Holds("K7M2QX"));
        Assert.Null(await lease.GetOwnerAsync("K7M2QX", CancellationToken.None));
        Assert.Null(await lease.EndedForAsync("K7M2QX", CancellationToken.None));
        await lease.RenewAllAsync(CancellationToken.None);
        Assert.True(lease.Holds("K7M2QX"));
        await lease.ReleaseAsync("K7M2QX", CancellationToken.None);
        Assert.False(lease.Holds("K7M2QX"));
    }

    [Fact]
    public void Replica_id_comes_from_pod_name_or_is_unique_per_process()
    {
        Assert.Equal("hacek-api-7d9f-x2k4", new ReplicaIdentity("hacek-api-7d9f-x2k4").Id);
        var a = new ReplicaIdentity(null).Id;
        var b = new ReplicaIdentity("").Id;
        Assert.StartsWith(Environment.MachineName, a);
        Assert.NotEqual(a, b);
    }
}
