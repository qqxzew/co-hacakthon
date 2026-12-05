// Owner: rooms-hub. InMemorySnapshotStore is complete (tests and Redis-down fallback).

using System.Collections.Concurrent;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Time;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>Process-local snapshots with expiry. Used in tests and as the fallback of
/// <see cref="ResilientSnapshotStore"/>.</summary>
public sealed class InMemorySnapshotStore(IClock clock) : ISnapshotStore
{
    private readonly ConcurrentDictionary<string, (byte[] Json, DateTimeOffset ExpiresAt)> _items = new(StringComparer.Ordinal);

    public Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct)
    {
        _items[code] = (json, expiresAt);
        return Task.CompletedTask;
    }

    public Task<byte[]?> LoadAsync(string code, CancellationToken ct) =>
        Task.FromResult(_items.TryGetValue(code, out var item) && item.ExpiresAt > clock.UtcNow ? item.Json : null);

    public Task<bool> ExistsAsync(string code, CancellationToken ct) =>
        Task.FromResult(_items.TryGetValue(code, out var item) && item.ExpiresAt > clock.UtcNow);

    public Task DeleteAsync(string code, CancellationToken ct)
    {
        _items.TryRemove(code, out _);
        return Task.CompletedTask;
    }
}

/// <summary>room:{code}:state with an absolute expiry (SET … PXAT RoomState.ExpiresAt, one command).
/// Short timeouts; on a Redis error it throws so <see cref="ResilientSnapshotStore"/> can fall back.</summary>
public sealed class RedisSnapshotStore : ISnapshotStore
{
    /// <summary>Per-operation budget; a slow Redis must not stall the room loop.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(500);

    private readonly IConnectionMultiplexer _redis;

    public RedisSnapshotStore(IConnectionMultiplexer redis)
    {
        ArgumentNullException.ThrowIfNull(redis);
        _redis = redis;
    }

    public async Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct)
    {
        EnsureConnected();
        // SET … PXAT: value and absolute expiry in one command (the TTL never extends past the room's ExpiresAt).
        await _redis.GetDatabase()
            .StringSetAsync(RoomKeys.State(code), json, new Expiration(expiresAt.UtcDateTime))
            .WaitAsync(Timeout, ct).ConfigureAwait(false);
    }

    public async Task<byte[]?> LoadAsync(string code, CancellationToken ct)
    {
        EnsureConnected();
        var value = await _redis.GetDatabase().StringGetAsync(RoomKeys.State(code)).WaitAsync(Timeout, ct).ConfigureAwait(false);
        return value.IsNull ? null : (byte[]?)value;
    }

    public Task<bool> ExistsAsync(string code, CancellationToken ct)
    {
        EnsureConnected();
        return _redis.GetDatabase().KeyExistsAsync(RoomKeys.State(code)).WaitAsync(Timeout, ct);
    }

    public Task DeleteAsync(string code, CancellationToken ct)
    {
        EnsureConnected();
        return _redis.GetDatabase()
            .KeyDeleteAsync([RoomKeys.State(code), RoomKeys.Owner(code), RoomKeys.Commands(code)])
            .WaitAsync(Timeout, ct);
    }

    /// <summary>Fail fast while the multiplexer is disconnected: otherwise every call waits out <see cref="Timeout"/>
    /// in the backlog, and the room loop (which awaits each snapshot) stalls ~500 ms per command while Redis is down.</summary>
    private void EnsureConnected()
    {
        if (!_redis.IsConnected)
            throw new InvalidOperationException("Redis is not connected.");
    }
}

/// <summary>The registered ISnapshotStore: Redis first (timeout ~500 ms), in-memory on failure; never throws.
/// Writes always go to memory too, so a Redis outage mid-lesson loses nothing on this replica. Logs room code
/// and error type only.</summary>
public sealed class ResilientSnapshotStore : ISnapshotStore
{
    private readonly RedisSnapshotStore _redis;
    private readonly InMemorySnapshotStore _memory;
    private readonly ILogger<ResilientSnapshotStore> _logger;

    public ResilientSnapshotStore(RedisSnapshotStore redis, InMemorySnapshotStore memory, ILogger<ResilientSnapshotStore> logger)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _memory = memory;
        _logger = logger;
    }

    public async Task SaveAsync(string code, byte[] json, DateTimeOffset expiresAt, CancellationToken ct)
    {
        await _memory.SaveAsync(code, json, expiresAt, ct).ConfigureAwait(false);
        try
        {
            await _redis.SaveAsync(code, json, expiresAt, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsRedisFailure(ex, ct))
        {
            Warn(code, "save", ex);
        }
    }

    public async Task<byte[]?> LoadAsync(string code, CancellationToken ct)
    {
        try
        {
            var json = await _redis.LoadAsync(code, ct).ConfigureAwait(false);
            if (json is not null)
                return json;
        }
        catch (Exception ex) when (IsRedisFailure(ex, ct))
        {
            Warn(code, "load", ex);
        }
        // Redis down, or the snapshot was only written while Redis was down.
        return await _memory.LoadAsync(code, ct).ConfigureAwait(false);
    }

    public async Task<bool> ExistsAsync(string code, CancellationToken ct)
    {
        if (await _memory.ExistsAsync(code, ct).ConfigureAwait(false))
            return true;
        try
        {
            return await _redis.ExistsAsync(code, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsRedisFailure(ex, ct))
        {
            Warn(code, "exists", ex);
            return false;
        }
    }

    public async Task DeleteAsync(string code, CancellationToken ct)
    {
        await _memory.DeleteAsync(code, ct).ConfigureAwait(false);
        try
        {
            await _redis.DeleteAsync(code, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsRedisFailure(ex, ct))
        {
            // The key still expires at the room's ExpiresAt (absolute TTL).
            Warn(code, "delete", ex);
        }
    }

    /// <summary>Everything except the caller's own cancellation degrades to memory.</summary>
    private static bool IsRedisFailure(Exception ex, CancellationToken ct) =>
        !(ex is OperationCanceledException && ct.IsCancellationRequested);

    private void Warn(string code, string operation, Exception ex) =>
        _logger.LogWarning("Room {Code}: Redis snapshot {Operation} failed ({ErrorType}); using memory",
            code, operation, ex.GetType().Name);
}
