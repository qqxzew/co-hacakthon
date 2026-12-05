// Owner: rooms-hub (multi-replica). ARCHITECTURE.md "Multi-replica".

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using StackExchange.Redis;

namespace Hacek.Api.Infrastructure.Rooms;

public enum RemoteKind
{
    /// <summary>A GameHub method of a connection on another replica (request/response).</summary>
    Hub,

    /// <summary>Fire and forget: React, the connection's disconnect, the ack of a Join/HostJoin reply.</summary>
    Post,

    /// <summary>A REST read on the room (GET /api/rooms/{code}, …/report).</summary>
    Query,
}

public enum RemoteStatus
{
    /// <summary>Executed; <see cref="RemoteReply.Result"/> holds the JSON result (null for void methods).</summary>
    Ok,

    /// <summary>Rejected; <see cref="RemoteReply.Error"/> is the HubErrorCode wire name.</summary>
    Error,

    /// <summary>No other replica owns the room (free, or ours): handle it locally.</summary>
    NotOwned,

    /// <summary>The owner has never seen this connection (ownership moved): the client must reconnect and join.</summary>
    Unknown,

    /// <summary>The owner did not answer in time, or Redis failed mid-call.</summary>
    Unavailable,
}

/// <param name="Args">Arguments as contract JSON (HacekJson), in parameter order.</param>
public sealed record RemoteRequest(RemoteKind Kind, string Method, string? ConnectionId, JsonElement[] Args);

/// <param name="CallId">Correlation id of the call (the Join/HostJoin ack refers to it).</param>
public sealed record RemoteReply(RemoteStatus Status, string? Error = null, JsonElement? Result = null, string? CallId = null)
{
    public static readonly RemoteReply NotOwned = new(RemoteStatus.NotOwned);
    public static readonly RemoteReply Unknown = new(RemoteStatus.Unknown);
    public static readonly RemoteReply Unavailable = new(RemoteStatus.Unavailable);

    public static RemoteReply Ok(JsonElement? result) => new(RemoteStatus.Ok, Result: result);

    public static RemoteReply Failed(string wireCode) => new(RemoteStatus.Error, Error: wireCode);
}

/// <summary>Routes a call to the replica that owns the room (ARCHITECTURE.md "Multi-replica").</summary>
public interface ICommandBus
{
    /// <summary>False with one replica / no Redis: every room is handled locally.</summary>
    bool IsActive { get; }

    /// <summary>Sends the call to the owning replica and returns its reply; <see cref="RemoteStatus.NotOwned"/>
    /// when the room is free or owned by this replica (the caller then handles it locally).</summary>
    Task<RemoteReply> SendAsync(string code, RemoteRequest request, CancellationToken ct);

    /// <summary>Fire and forget to the owning replica (dropped when nobody owns the room).</summary>
    void Post(string code, RemoteRequest request);
}

/// <summary>The owner side: executes calls forwarded from other replicas (<see cref="RemoteRoomCalls"/>).</summary>
public interface IRemoteRoomHandler
{
    Task<RemoteReply> HandleAsync(string code, string callId, RemoteRequest request, CancellationToken ct);
}

/// <summary>One replica: nothing is ever forwarded.</summary>
public sealed class LocalCommandBus : ICommandBus
{
    public bool IsActive => false;

    public Task<RemoteReply> SendAsync(string code, RemoteRequest request, CancellationToken ct) =>
        Task.FromResult(RemoteReply.NotOwned);

    public void Post(string code, RemoteRequest request)
    {
    }
}

/// <summary>
/// Request/response over Redis pub/sub. Every replica subscribes to its own channel <c>hacek:replica:{id}</c>
/// (requests and replies). A sender reads the room's lease (owner id), publishes the request with a correlation id
/// and its own id, and awaits the reply (timeout → <see cref="RemoteStatus.Unavailable"/>). PUBLISH returning 0
/// means the owner's process is gone: the sender retries until the dead owner's lease expires (≤ TTL), then the room
/// is free and the caller restores it locally. A live replica that does not own the room (mid-restore, shutting down)
/// answers <see cref="RemoteStatus.NotOwned"/> and the sender retries the same way.
/// Messages carry room codes, connection ids and contract JSON (ids only); none of it is ever logged.
/// </summary>
public sealed class RedisCommandBus : ICommandBus, IAsyncDisposable
{
    public static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Longest wait for a dead owner's lease to expire (TTL 15 s + margin).</summary>
    public static readonly TimeSpan DefaultOwnerWait = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan PublishTimeout = TimeSpan.FromMilliseconds(1000);

    private static readonly JsonSerializerOptions EnvelopeJson = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<string, TaskCompletionSource<RemoteReply>> _pending = new(StringComparer.Ordinal);
    private readonly IConnectionMultiplexer _redis;
    private readonly IRoomLease _lease;
    private readonly IServiceProvider _services;
    private readonly ILogger<RedisCommandBus> _logger;
    private readonly TimeSpan _replyTimeout;
    private readonly TimeSpan _ownerWait;
    private readonly CancellationTokenSource _stop = new();
    private ChannelMessageQueue? _own;
    private ChannelMessageQueue? _handoff;
    private Task _subscribeLoop = Task.CompletedTask;
    private volatile bool _subscribed;
    private volatile bool _accepting = true;
    private int _disposed;

    public RedisCommandBus(IConnectionMultiplexer redis, IRoomLease lease, IServiceProvider services, ILogger<RedisCommandBus> logger,
        TimeSpan? replyTimeout = null, TimeSpan? ownerWait = null)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _lease = lease;
        _services = services;
        _logger = logger;
        _replyTimeout = replyTimeout ?? DefaultReplyTimeout;
        _ownerWait = ownerWait ?? DefaultOwnerWait;
    }

    /// <summary>A replica that shut down released this room; any replica may restore it now.</summary>
    public event Action<string>? Handoff;

    public bool IsActive => _subscribed && _redis.IsConnected;

    /// <summary>Subscribes the replica's channel; while Redis is down it keeps trying in the background (the bus is
    /// inactive until then, so every room is local). StackExchange.Redis re-subscribes after reconnects itself.</summary>
    public Task StartAsync()
    {
        _subscribeLoop = Task.Run(SubscribeLoopAsync);
        return Task.CompletedTask;
    }

    /// <summary>Shutdown: forwarded calls get <see cref="RemoteStatus.NotOwned"/> (their senders retry until this
    /// replica released its leases, then restore the rooms themselves).</summary>
    public void StopAccepting() => _accepting = false;

    public async Task<RemoteReply> SendAsync(string code, RemoteRequest request, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentNullException.ThrowIfNull(request);
        if (!IsActive)
            return RemoteReply.NotOwned;

        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            string? owner;
            try
            {
                owner = await _lease.GetOwnerAsync(code, ct).ConfigureAwait(false);
            }
            catch (LeaseUnknownException ex)
            {
                // Never treat "Redis did not answer" as "nobody owns it" (that would restore a second copy here).
                _logger.LogWarning("Room {Code}: {Method} not forwarded, owner unknown ({ErrorType})", code, request.Method,
                    ex.InnerException?.GetType().Name);
                return RemoteReply.Unavailable;
            }
            if (owner is null || owner == _lease.ReplicaId)
                return RemoteReply.NotOwned;

            var id = Guid.NewGuid().ToString("N");
            var reply = new TaskCompletionSource<RemoteReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = reply;
            try
            {
                long receivers;
                try
                {
                    receivers = await PublishAsync(owner, new Envelope(Envelope.RequestType, id, _lease.ReplicaId, code, request, null, true))
                        .WaitAsync(PublishTimeout, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
                {
                    _logger.LogWarning("Room {Code}: {Method} not forwarded ({ErrorType})", code, request.Method, ex.GetType().Name);
                    return RemoteReply.Unavailable;
                }

                if (receivers > 0)
                {
                    RemoteReply answer;
                    try
                    {
                        answer = await reply.Task.WaitAsync(_replyTimeout, ct).ConfigureAwait(false);
                    }
                    catch (TimeoutException)
                    {
                        _logger.LogWarning("Room {Code}: {Method} got no reply from the owner replica", code, request.Method);
                        return RemoteReply.Unavailable;
                    }
                    if (answer.Status != RemoteStatus.NotOwned)
                        return answer with { CallId = id };
                }
            }
            finally
            {
                _pending.TryRemove(id, out _);
            }

            // Nobody listens on the owner's channel (its process is gone) or it no longer owns the room:
            // wait for the lease to move (released, or expired after the TTL).
            if (Stopwatch.GetElapsedTime(started) > _ownerWait)
            {
                _logger.LogWarning("Room {Code}: owner replica unreachable", code);
                return RemoteReply.Unavailable;
            }
            await Task.Delay(RetryDelay, ct).ConfigureAwait(false);
        }
    }

    public void Post(string code, RemoteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(code) || !IsActive)
            return;
        _ = Task.Run(async () =>
        {
            try
            {
                var owner = await _lease.GetOwnerAsync(code, CancellationToken.None).ConfigureAwait(false);
                if (owner is null)
                    return;
                var id = Guid.NewGuid().ToString("N");
                if (owner == _lease.ReplicaId)
                {
                    // Ownership came here meanwhile: handle it in-process.
                    await Handler.HandleAsync(code, id, request, CancellationToken.None).ConfigureAwait(false);
                    return;
                }
                await PublishAsync(owner, new Envelope(Envelope.RequestType, id, _lease.ReplicaId, code, request, null, false))
                    .WaitAsync(PublishTimeout).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Room {Code}: {Method} not posted ({ErrorType})", code, request.Method, ex.GetType().Name);
            }
        });
    }

    /// <summary>Announces rooms this replica released at shutdown (best effort).</summary>
    public async Task AnnounceHandoffAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(codes);
        if (codes.Count == 0 || !_redis.IsConnected)
            return;
        var subscriber = _redis.GetSubscriber();
        foreach (var code in codes)
        {
            try
            {
                await subscriber.PublishAsync(RedisChannel.Literal(RoomKeys.HandoffChannel), code)
                    .WaitAsync(PublishTimeout, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Room {Code}: handoff not announced ({ErrorType})", code, ex.GetType().Name);
                return;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Registered as itself and as ICommandBus: the container disposes it twice.
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _accepting = false;
        await _stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await _subscribeLoop.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        _subscribed = false;
        foreach (var queue in new[] { _own, _handoff })
        {
            if (queue is null)
                continue;
            try
            {
                await queue.UnsubscribeAsync().WaitAsync(PublishTimeout).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The connection is going away anyway.
            }
        }
        foreach (var pending in _pending.Values)
            pending.TrySetResult(RemoteReply.Unavailable);
        _stop.Dispose();
    }

    private IRemoteRoomHandler Handler => _services.GetRequiredService<IRemoteRoomHandler>();

    private async Task SubscribeLoopAsync()
    {
        var delay = TimeSpan.FromMilliseconds(500);
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var subscriber = _redis.GetSubscriber();
                _own = await subscriber.SubscribeAsync(RedisChannel.Literal(RoomKeys.ReplicaChannel(_lease.ReplicaId)))
                    .ConfigureAwait(false);
                _own.OnMessage(OnMessage);
                _handoff = await subscriber.SubscribeAsync(RedisChannel.Literal(RoomKeys.HandoffChannel)).ConfigureAwait(false);
                _handoff.OnMessage(OnHandoff);
                _subscribed = true;
                _logger.LogInformation("Command bus subscribed (replica {Replica})", _lease.ReplicaId);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Command bus not subscribed yet ({ErrorType})", ex.GetType().Name);
            }
            try
            {
                await Task.Delay(delay, _stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            delay = TimeSpan.FromMilliseconds(Math.Min(10_000, delay.TotalMilliseconds * 2));
        }
    }

    private void OnMessage(ChannelMessage message)
    {
        Envelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<Envelope>((byte[])message.Message!, EnvelopeJson);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Command bus: unreadable message ({ErrorType})", ex.GetType().Name);
            return;
        }
        if (envelope is null)
            return;

        if (envelope.Type == Envelope.ResponseType)
        {
            if (envelope.Reply is { } reply && _pending.TryRemove(envelope.Id, out var waiter))
                waiter.TrySetResult(reply);
            return;
        }
        if (envelope.Type == Envelope.RequestType && envelope.Request is not null)
            _ = Task.Run(() => HandleRequestAsync(envelope));
    }

    private void OnHandoff(ChannelMessage message)
    {
        var code = message.Message.ToString();
        if (!string.IsNullOrEmpty(code) && _accepting)
            Handoff?.Invoke(code);
    }

    private async Task HandleRequestAsync(Envelope envelope)
    {
        RemoteReply reply;
        if (!_accepting)
        {
            reply = RemoteReply.NotOwned;
        }
        else
        {
            try
            {
                using var timeout = new CancellationTokenSource(_replyTimeout);
                reply = await Handler.HandleAsync(envelope.Code, envelope.Id, envelope.Request!, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Room {Code}: forwarded {Method} failed ({ErrorType})", envelope.Code, envelope.Request!.Method,
                    ex.GetType().Name);
                reply = RemoteReply.Failed("invalid");
            }
        }
        if (!envelope.WantsReply)
            return;
        try
        {
            await PublishAsync(envelope.From, new Envelope(Envelope.ResponseType, envelope.Id, _lease.ReplicaId, envelope.Code, null, reply, false))
                .WaitAsync(PublishTimeout).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Room {Code}: reply not sent ({ErrorType})", envelope.Code, ex.GetType().Name);
        }
    }

    private Task<long> PublishAsync(string replica, Envelope envelope) =>
        _redis.GetSubscriber().PublishAsync(RedisChannel.Literal(RoomKeys.ReplicaChannel(replica)),
            JsonSerializer.SerializeToUtf8Bytes(envelope, EnvelopeJson));

    private sealed record Envelope(string Type, string Id, string From, string Code, RemoteRequest? Request, RemoteReply? Reply, bool WantsReply)
    {
        public const string RequestType = "req";
        public const string ResponseType = "rep";
    }
}
