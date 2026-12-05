using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace Hacek.Api.Tests.Rooms;

/// <summary>Redis is unreachable (closed port): the resilient store must degrade to memory and never throw.</summary>
public sealed class SnapshotStoreTests : IAsyncLifetime
{
    private readonly FakeClock _clock = new();
    private IConnectionMultiplexer _redis = null!;
    private ResilientSnapshotStore _store = null!;

    public async Task InitializeAsync()
    {
        var options = ConfigurationOptions.Parse("127.0.0.1:1,connectTimeout=200,connectRetry=0");
        options.AbortOnConnectFail = false;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        _redis = await ConnectionMultiplexer.ConnectAsync(options);
        _store = new ResilientSnapshotStore(new RedisSnapshotStore(_redis), new InMemorySnapshotStore(_clock),
            NullLogger<ResilientSnapshotStore>.Instance);
    }

    public async Task DisposeAsync() => await _redis.DisposeAsync();

    [Fact]
    public async Task Redis_down_save_load_exists_delete_use_memory()
    {
        var json = "{\"code\":\"K7M2QX\"}"u8.ToArray();

        await _store.SaveAsync("K7M2QX", json, _clock.UtcNow.AddHours(3), CancellationToken.None);

        Assert.Equal(json, await _store.LoadAsync("K7M2QX", CancellationToken.None));
        Assert.True(await _store.ExistsAsync("K7M2QX", CancellationToken.None));
        Assert.False(await _store.ExistsAsync("ZZZZZZ", CancellationToken.None));

        await _store.DeleteAsync("K7M2QX", CancellationToken.None);

        Assert.Null(await _store.LoadAsync("K7M2QX", CancellationToken.None));
        Assert.False(await _store.ExistsAsync("K7M2QX", CancellationToken.None));
    }

    [Fact]
    public async Task Expired_snapshots_are_gone()
    {
        await _store.SaveAsync("K7M2QX", [1, 2, 3], _clock.UtcNow.AddMinutes(1), CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Null(await _store.LoadAsync("K7M2QX", CancellationToken.None));
        Assert.False(await _store.ExistsAsync("K7M2QX", CancellationToken.None));
    }

    [Fact]
    public async Task Plain_redis_store_throws_so_the_wrapper_can_fall_back()
    {
        var redis = new RedisSnapshotStore(_redis);
        await Assert.ThrowsAnyAsync<Exception>(() => redis.LoadAsync("K7M2QX", CancellationToken.None));
    }
}
