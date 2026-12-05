// Owner: rooms-hub.

using System.Collections.Concurrent;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Per-connection token bucket for player methods and Join/HostJoin (burst 10, 5/s refill).
/// Over the limit: 'rateLimited'. React has its own bucket (<see cref="ReactRateLimiter"/>), so emoji taps never
/// starve gameplay input. Host lesson commands are not limited. Entries are removed on disconnect.</summary>
public sealed class HubRateLimiter(TimeProvider? time = null, double burst = HubRateLimiter.Burst, double refillPerSecond = HubRateLimiter.RefillPerSecond)
{
    public const double Burst = 10;
    public const double RefillPerSecond = 5;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly double _burst = burst;
    private readonly double _refill = refillPerSecond;
    private readonly ConcurrentDictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);

    public int Count => _buckets.Count;

    public bool TryAcquire(string connectionId)
    {
        ArgumentNullException.ThrowIfNull(connectionId);
        var now = _time.GetTimestamp();
        var bucket = _buckets.GetOrAdd(connectionId, static (_, x) => new Bucket(x.now, x.burst), (now, burst: _burst));
        lock (bucket)
        {
            var elapsed = _time.GetElapsedTime(bucket.LastRefill, now).TotalSeconds;
            if (elapsed > 0)
            {
                bucket.Tokens = Math.Min(_burst, bucket.Tokens + elapsed * _refill);
                bucket.LastRefill = now;
            }

            if (bucket.Tokens < 1)
                return false;
            bucket.Tokens -= 1;
            return true;
        }
    }

    public void Forget(string connectionId)
    {
        if (connectionId is not null)
            _buckets.TryRemove(connectionId, out _);
    }

    private sealed class Bucket(long now, double tokens)
    {
        public double Tokens { get; set; } = tokens;
        public long LastRefill { get; set; } = now;
    }
}

/// <summary>React's own per-connection bucket (burst 2, 1/s). Over it the emoji is dropped silently; the room's
/// 10 s cooldown drops most of them anyway. Entries are removed on disconnect.</summary>
public sealed class ReactRateLimiter(TimeProvider? time = null)
{
    public const double Burst = 2;
    public const double RefillPerSecond = 1;

    private readonly HubRateLimiter _inner = new(time, Burst, RefillPerSecond);

    public int Count => _inner.Count;

    public bool TryAcquire(string connectionId) => _inner.TryAcquire(connectionId);

    public void Forget(string connectionId) => _inner.Forget(connectionId);
}
