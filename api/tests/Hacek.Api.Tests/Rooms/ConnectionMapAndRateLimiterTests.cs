using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Rooms;

namespace Hacek.Api.Tests.Rooms;

public sealed class ConnectionMapTests
{
    [Fact]
    public void Set_get_remove()
    {
        var map = new ConnectionMap();
        map.Set("c1", new ConnectionInfo("K7M2QX", ConnectionRole.Host, null));

        Assert.Equal(new ConnectionInfo("K7M2QX", ConnectionRole.Host, null), map.Get("c1"));
        Assert.Null(map.Get("c2"));

        map.Remove("c1");
        Assert.Null(map.Get("c1"));
    }

    [Fact]
    public void Remove_player_takes_every_connection_of_that_player_only()
    {
        var map = new ConnectionMap();
        map.Set("a", new ConnectionInfo("K7M2QX", ConnectionRole.Player, "p1"));
        map.Set("b", new ConnectionInfo("K7M2QX", ConnectionRole.Player, "p1"));
        map.Set("c", new ConnectionInfo("K7M2QX", ConnectionRole.Player, "p2"));
        map.Set("d", new ConnectionInfo("ZZZZZZ", ConnectionRole.Player, "p1"));

        var removed = map.RemovePlayer("K7M2QX", "p1");

        Assert.Equal(["a", "b"], removed.Order());
        Assert.Null(map.Get("a"));
        Assert.NotNull(map.Get("c"));
        Assert.NotNull(map.Get("d"));
    }

    [Fact]
    public void Remove_room_takes_hosts_and_players_of_that_room()
    {
        var map = new ConnectionMap();
        map.Set("h", new ConnectionInfo("K7M2QX", ConnectionRole.Host, null));
        map.Set("p", new ConnectionInfo("K7M2QX", ConnectionRole.Player, "p1"));
        map.Set("o", new ConnectionInfo("ZZZZZZ", ConnectionRole.Host, null));

        var removed = map.RemoveRoom("K7M2QX");

        Assert.Equal(["h", "p"], removed.Select(r => r.Key).Order());
        Assert.Equal(1, map.Count);
        Assert.NotNull(map.Get("o"));
    }
}

public sealed class HubRateLimiterTests
{
    private sealed class ManualTime : TimeProvider
    {
        public long Ticks { get; set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
        public void Advance(TimeSpan by) => Ticks += by.Ticks;
    }

    [Fact]
    public void Burst_of_ten_then_five_per_second()
    {
        var time = new ManualTime();
        var limiter = new HubRateLimiter(time);

        for (var i = 0; i < 10; i++)
            Assert.True(limiter.TryAcquire("c1"));
        Assert.False(limiter.TryAcquire("c1"));
        Assert.True(limiter.TryAcquire("c2")); // per connection

        time.Advance(TimeSpan.FromMilliseconds(200)); // one token back
        Assert.True(limiter.TryAcquire("c1"));
        Assert.False(limiter.TryAcquire("c1"));

        time.Advance(TimeSpan.FromMinutes(1)); // refill caps at the burst
        for (var i = 0; i < 10; i++)
            Assert.True(limiter.TryAcquire("c1"));
        Assert.False(limiter.TryAcquire("c1"));
    }

    [Fact]
    public void Forget_drops_the_bucket()
    {
        var limiter = new HubRateLimiter(new ManualTime());
        for (var i = 0; i < 10; i++)
            limiter.TryAcquire("c1");

        limiter.Forget("c1");

        Assert.Equal(0, limiter.Count);
        Assert.True(limiter.TryAcquire("c1"));
    }
}
