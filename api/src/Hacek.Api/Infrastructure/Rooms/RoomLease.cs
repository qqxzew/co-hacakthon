// Owner: rooms-hub (multi-replica). ARCHITECTURE.md "Multi-replica".

using System.Collections.Concurrent;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// Room ownership: lease <c>room:{code}:owner</c> = replica id (TTL 15 s, renewed every 5 s). Exactly one replica
/// runs a room; the others forward commands to it (<see cref="ICommandBus"/>). Also the cross-replica "ended"
/// marker <c>room:{code}:ended</c> (no data, just the code), so every replica answers 'roomEnded' for a closed room.
/// </summary>
public interface IRoomLease
{
    /// <summary>The value this replica writes into its leases.</summary>
    string ReplicaId { get; }

    /// <summary>True when this replica owns (or just took) the room. Redis disconnected: true (single-replica
    /// fallback). Redis connected but the call failed or timed out: false (never claim a room on an unknown answer).</summary>
    Task<bool> TryAcquireAsync(string code, CancellationToken ct);

    /// <summary>Gives the lease up if it is still ours (compare-and-delete). Never throws.</summary>
    Task ReleaseAsync(string code, CancellationToken ct);

    /// <summary>The owning replica id; null when the room is free, or Redis is disconnected (act locally). Throws
    /// <see cref="LeaseUnknownException"/> when Redis is connected but did not answer (the owner is unknown).</summary>
    Task<string?> GetOwnerAsync(string code, CancellationToken ct);

    /// <summary>This replica believes it holds the lease (local view, no Redis call).</summary>
    bool Holds(string code);

    /// <summary>Raised (on the renew loop) when another replica holds a lease this replica thought it held.</summary>
    event Action<string>? Lost;

    /// <summary>Marks the code as ended for every replica until <paramref name="until"/>. Never throws.</summary>
    Task MarkEndedAsync(string code, DateTimeOffset until, CancellationToken ct);

    /// <summary>How long the code stays ended (another replica closed it), or null. Never throws.</summary>
    Task<TimeSpan?> EndedForAsync(string code, CancellationToken ct);

    /// <summary>Shutdown: stop renewing (the leases then expire unless released).</summary>
    void StopRenewing();
}

/// <summary>Redis is connected but did not answer a lease read in time: the room's owner is unknown.</summary>
public sealed class LeaseUnknownException(Exception inner) : Exception("Room owner unknown.", inner);

/// <summary>One replica, no Redis: every lease is ours, nothing is shared (tests and the no-Redis fallback).</summary>
public sealed class SingleReplicaLease : IRoomLease
{
    public string ReplicaId => "local";

    public event Action<string>? Lost
    {
        add { }
        remove { }
    }

    public Task<bool> TryAcquireAsync(string code, CancellationToken ct) => Task.FromResult(true);

    public Task ReleaseAsync(string code, CancellationToken ct) => Task.CompletedTask;

    public Task<string?> GetOwnerAsync(string code, CancellationToken ct) => Task.FromResult<string?>(null);

    public bool Holds(string code) => true;

    public Task MarkEndedAsync(string code, DateTimeOffset until, CancellationToken ct) => Task.CompletedTask;

    public Task<TimeSpan?> EndedForAsync(string code, CancellationToken ct) => Task.FromResult<TimeSpan?>(null);

    public void StopRenewing()
    {
    }
}

/// <summary>
/// Redis leases: acquire = <c>SET NX PX</c> (or extend when the value is already ours), renew = Lua
/// compare-and-extend, release = Lua compare-and-delete. A renew that finds another replica's id raises
/// <see cref="Lost"/>; a renew that finds the key gone (Redis restarted, or it was down longer than the TTL)
/// takes it again. Redis disconnected: every operation degrades to "this replica owns it" and that is logged once,
/// until Redis answers again. Redis connected but slow (timeout) or failing: acquire is refused and an owner read
/// throws <see cref="LeaseUnknownException"/>, so a non-owner never starts a second copy of a live room. Logs carry room codes only.
/// </summary>
public sealed class RedisRoomLease : IRoomLease, IAsyncDisposable
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DefaultRenewEvery = TimeSpan.FromSeconds(5);

    /// <summary>Per-operation budget; lease calls sit on room creation and hub paths.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(500);

    // KEYS[1] = owner key, ARGV[1] = replica id, ARGV[2] = ttl ms. 1 = extended, 2 = taken again (was gone), 0 = other owner.
    private const string RenewScript = """
        local v = redis.call('GET', KEYS[1])
        if v == ARGV[1] then redis.call('PEXPIRE', KEYS[1], ARGV[2]) return 1 end
        if v == false then redis.call('SET', KEYS[1], ARGV[1], 'PX', ARGV[2]) return 2 end
        return 0
        """;

    // KEYS[1] = owner key, ARGV[1] = replica id. 1 = deleted, 0 = not ours.
    private const string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then return redis.call('DEL', KEYS[1]) end
        return 0
        """;

    private readonly ConcurrentDictionary<string, byte> _held = new(StringComparer.Ordinal);
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisRoomLease> _logger;
    private readonly TimeSpan _ttl;
    private readonly TimeSpan _renewEvery;
    private readonly CancellationTokenSource _stop = new();
    private Task _renewLoop = Task.CompletedTask;
    private int _degraded;
    private int _started;
    private int _disposed;

    public RedisRoomLease(IConnectionMultiplexer redis, ReplicaIdentity identity, ILogger<RedisRoomLease> logger,
        TimeSpan? ttl = null, TimeSpan? renewEvery = null)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _logger = logger;
        ReplicaId = identity.Id;
        _ttl = ttl ?? DefaultTtl;
        _renewEvery = renewEvery ?? DefaultRenewEvery;
    }

    public string ReplicaId { get; }

    public event Action<string>? Lost;

    /// <summary>Codes this replica holds (diagnostics, tests).</summary>
    public IReadOnlyCollection<string> Held => [.. _held.Keys];

    /// <summary>Starts the renew loop (once). Called by the replica lifecycle at host start.</summary>
    public void StartRenewing()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
            _renewLoop = Task.Run(RenewLoopAsync);
    }

    public void StopRenewing()
    {
        try
        {
            _stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public bool Holds(string code) => code is not null && _held.ContainsKey(code);

    public async Task<bool> TryAcquireAsync(string code, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        if (!_redis.IsConnected)
        {
            Degraded(null);
            _held[code] = 0;
            return true;
        }
        try
        {
            var db = _redis.GetDatabase();
            var key = RoomKeys.Owner(code);
            var taken = await db.StringSetAsync(key, ReplicaId, _ttl, When.NotExists).WaitAsync(Timeout, ct).ConfigureAwait(false);
            if (!taken)
            {
                // Already ours (a re-acquire, or a container restart under the same POD_NAME): extend it.
                var renewed = (int)await db.ScriptEvaluateAsync(RenewScript, [key], [ReplicaId, (long)_ttl.TotalMilliseconds])
                    .WaitAsync(Timeout, ct).ConfigureAwait(false);
                taken = renewed != 0;
            }
            Healthy();
            if (taken)
                _held[code] = 0;
            return taken;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            if (!_redis.IsConnected)
            {
                // The connection dropped mid-call: single-replica fallback, as above.
                Degraded(ex);
                _held[code] = 0;
                return true;
            }
            // Connected but slow or failing: another replica may hold the room. Not acquired (callers forward or retry).
            _logger.LogWarning("Room {Code}: lease acquire indeterminate ({ErrorType})", code, ex.GetType().Name);
            return false;
        }
    }

    public async Task ReleaseAsync(string code, CancellationToken ct)
    {
        if (code is null || !_held.TryRemove(code, out _) || !_redis.IsConnected)
            return;
        try
        {
            await _redis.GetDatabase().ScriptEvaluateAsync(ReleaseScript, [RoomKeys.Owner(code)], [ReplicaId])
                .WaitAsync(Timeout, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The key still expires after the TTL.
            _logger.LogWarning("Room {Code}: lease release failed ({ErrorType})", code, ex.GetType().Name);
        }
    }

    public async Task<string?> GetOwnerAsync(string code, CancellationToken ct)
    {
        if (code is null || !_redis.IsConnected)
            return null;
        try
        {
            var value = await _redis.GetDatabase().StringGetAsync(RoomKeys.Owner(code)).WaitAsync(Timeout, ct).ConfigureAwait(false);
            return value.IsNull ? null : value.ToString();
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            if (!_redis.IsConnected)
            {
                Degraded(ex);
                return null;
            }
            // Connected but no answer: "free" would send the caller to a local restore of a room that may be live
            // elsewhere. Report it as unknown instead.
            throw new LeaseUnknownException(ex);
        }
    }

    public async Task MarkEndedAsync(string code, DateTimeOffset until, CancellationToken ct)
    {
        if (code is null || !_redis.IsConnected)
            return;
        try
        {
            await _redis.GetDatabase().StringSetAsync(RoomKeys.Ended(code), "1", new Expiration(until.UtcDateTime))
                .WaitAsync(Timeout, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Room {Code}: ended marker not written ({ErrorType})", code, ex.GetType().Name);
        }
    }

    public async Task<TimeSpan?> EndedForAsync(string code, CancellationToken ct)
    {
        if (code is null || !_redis.IsConnected)
            return null;
        try
        {
            var ttl = await _redis.GetDatabase().KeyTimeToLiveAsync(RoomKeys.Ended(code)).WaitAsync(Timeout, ct).ConfigureAwait(false);
            return ttl is { } left && left > TimeSpan.Zero ? left : null;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            Degraded(ex);
            return null;
        }
    }

    /// <summary>One renew pass over every held lease (the loop calls it; tests call it directly).</summary>
    public async Task RenewAllAsync(CancellationToken ct)
    {
        if (_held.IsEmpty)
            return;
        if (!_redis.IsConnected)
        {
            Degraded(null);
            return;
        }
        var db = _redis.GetDatabase();
        var ttlMs = (long)_ttl.TotalMilliseconds;
        foreach (var code in _held.Keys)
        {
            try
            {
                var result = (int)await db.ScriptEvaluateAsync(RenewScript, [RoomKeys.Owner(code)], [ReplicaId, ttlMs])
                    .WaitAsync(Timeout, ct).ConfigureAwait(false);
                Healthy();
                if (result != 0 || !_held.TryRemove(code, out _))
                    continue;
                _logger.LogWarning("Room {Code}: lease lost to another replica", code);
                RaiseLost(code);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Degraded(ex);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Registered as itself and as IRoomLease: the container disposes it twice.
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        StopRenewing();
        try
        {
            await _renewLoop.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        _stop.Dispose();
    }

    private async Task RenewLoopAsync()
    {
        using var timer = new PeriodicTimer(_renewEvery);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token).ConfigureAwait(false))
                await RenewAllAsync(_stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void RaiseLost(string code)
    {
        try
        {
            Lost?.Invoke(code);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Room {Code}: lease-lost handler failed ({ErrorType})", code, ex.GetType().Name);
        }
    }

    private void Degraded(Exception? ex)
    {
        if (Interlocked.Exchange(ref _degraded, 1) == 0)
            _logger.LogWarning("Redis unreachable ({ErrorType}): room leases fall back to this replica only",
                ex?.GetType().Name ?? "not connected");
    }

    private void Healthy()
    {
        if (Interlocked.Exchange(ref _degraded, 0) == 1)
            _logger.LogInformation("Redis reachable again: room leases are shared across replicas");
    }
}
