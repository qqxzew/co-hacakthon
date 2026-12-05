// Owner: rooms-hub.

using System.Collections.Concurrent;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Reports;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Time;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>
/// The rooms this replica owns (ConcurrentDictionary&lt;code, Room&gt;) plus tombstones of closed codes
/// (→ 'roomEnded' instead of 'roomNotFound', kept until the room's ExpiresAt). A room exists here only while this
/// replica holds its <see cref="IRoomLease"/>; other replicas forward to it (<see cref="ICommandBus"/>,
/// ARCHITECTURE.md "Multi-replica"). Closed codes are also marked ended in Redis for the other replicas.
/// Logs carry room codes and counts only.
/// </summary>
public sealed class RoomRegistry : IRoomLifetime, IAsyncDisposable
{
    private const int MaxCodeAttempts = 50;

    private readonly ConcurrentDictionary<string, Entry> _rooms = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _tombstones = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<Task<RoomLookup>>> _restoring = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, FrozenReport> _reports = new(StringComparer.Ordinal);
    private readonly IRoomFactory _factory;
    private readonly IContentCatalog _content;
    private readonly ISnapshotStore _snapshots;
    private readonly IRoomLease _lease;
    private readonly IClock _clock;
    private readonly GameOptions _options;
    private readonly ILogger<RoomRegistry> _logger;
    private readonly CancellationTokenSource _shutdown = new();
    private volatile bool _stopping;

    public RoomRegistry(
        IRoomFactory factory,
        IContentCatalog content,
        ISnapshotStore snapshots,
        IRoomLease lease,
        IClock clock,
        IOptions<GameOptions> options,
        ILogger<RoomRegistry> logger)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(snapshots);
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _factory = factory;
        _content = content;
        _snapshots = snapshots;
        _lease = lease;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Shutdown has begun: no new rooms, no restores (other replicas take them over).</summary>
    public bool IsStopping => _stopping;

    /// <summary>New code (unique locally and in the snapshot store), tokens, RoomStateFactory.New, content snapshot,
    /// factory.Create(…, this), Start, first snapshot. Returns the contract response (joinUrl from
    /// Game:PublicBaseUrl).</summary>
    public async Task<RoomCreated> CreateAsync(CreateRoom request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        PruneTombstones();
        if (_stopping)
            throw new RoomLimitException();
        if (IsFull)
        {
            _logger.LogWarning("Room limit reached ({Rooms} live)", _rooms.Count);
            throw new RoomLimitException();
        }
        var content = await _content.GetAsync(ct).ConfigureAwait(false);

        for (var attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            var code = RoomTokens.NewCode();
            if (_rooms.ContainsKey(code) || IsEnded(code) || _restoring.ContainsKey(code)
                || await _snapshots.ExistsAsync(code, ct).ConfigureAwait(false))
                continue;
            if (!await _lease.TryAcquireAsync(code, ct).ConfigureAwait(false))
                continue;
            if (await _lease.EndedForAsync(code, ct).ConfigureAwait(false) is not null)
            {
                // Closed recently on another replica: keep answering 'roomEnded' for it.
                await _lease.ReleaseAsync(code, CancellationToken.None).ConfigureAwait(false);
                continue;
            }

            var hostToken = RoomTokens.NewToken();
            var teacherToken = RoomTokens.NewToken();
            var settings = new HostSettings(request.Grade, request.QuizMinutes, request.TrapsEnabled, request.Sound);
            var state = RoomStateFactory.New(code, hostToken, teacherToken, settings, _clock.UtcNow, RoomTokens.NewSeed(), _options);
            var room = _factory.Create(state, content, this);
            if (!_rooms.TryAdd(code, new Entry(room, state.ExpiresAt)))
                continue;

            // First snapshot before the loop starts (the loop owns the state from Start on).
            await _snapshots.SaveAsync(code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None)
                .ConfigureAwait(false);
            room.Start();
            _logger.LogInformation("Room {Code} created ({Rooms} live)", code, _rooms.Count);
            return new RoomCreated(code, hostToken, teacherToken, JoinUrl(code));
        }

        throw new InvalidOperationException("No free room code found.");
    }

    /// <summary>Live and restoring rooms reached Game:MaxRooms.</summary>
    public bool IsFull => _rooms.Count + _restoring.Count >= Math.Max(1, _options.MaxRooms);

    /// <summary>A live local room, or null.</summary>
    public Room? TryGet(string code) =>
        code is not null && _rooms.TryGetValue(code, out var entry) ? entry.Room : null;

    /// <summary>Local room, else restore from the snapshot store (RoomStateJson.Deserialize → factory.Create →
    /// Start), else null. Concurrent callers get the same instance.</summary>
    public async Task<Room?> GetOrRestoreAsync(string code, CancellationToken ct) =>
        (await LookupAsync(code, ct).ConfigureAwait(false)).Room;

    /// <summary>As <see cref="GetOrRestoreAsync"/>, but a miss tells "no such room" apart from "another replica
    /// holds (or just took) the lease": the caller then forwards to the owner instead of answering not-found.</summary>
    public async Task<RoomLookup> LookupAsync(string code, CancellationToken ct)
    {
        if (TryGet(code) is { } live)
            return new RoomLookup(live, false);
        if (code is null || IsEnded(code))
            return RoomLookup.Missing;

        // The restore removes its own entry when it finishes (also when every waiter gave up): misses are not
        // cached, hits are in _rooms by then, and nothing keeps a closed room's state reachable from here.
        Lazy<Task<RoomLookup>>? mine = null;
        mine = new Lazy<Task<RoomLookup>>(() => RestoreAndForgetAsync(code, mine!));
        var restore = _restoring.GetOrAdd(code, mine);
        return await restore.Value.WaitAsync(ct).ConfigureAwait(false);
    }

    private async Task<RoomLookup> RestoreAndForgetAsync(string code, Lazy<Task<RoomLookup>> self)
    {
        try
        {
            return await RestoreAsync(code).ConfigureAwait(false);
        }
        finally
        {
            _restoring.TryRemove(KeyValuePair.Create(code, self));
        }
    }

    /// <summary>GET …/report after EndLesson: the frozen class-aggregate report. Null = none (unknown code or
    /// expired); <paramref name="tokenOk"/> tells a wrong host token apart.</summary>
    public Report? GetFrozenReport(string code, string hostToken, out bool tokenOk)
    {
        tokenOk = false;
        if (code is null || !_reports.TryGetValue(code, out var frozen))
            return null;
        if (frozen.Until <= _clock.UtcNow)
        {
            _reports.TryRemove(KeyValuePair.Create(code, frozen));
            return null;
        }
        tokenOk = RoomTokens.Matches(hostToken ?? "", frozen.HostTokenHash);
        return frozen.Report;
    }

    /// <summary>The code belonged to a room that has closed ('roomEnded'), on this replica.</summary>
    public bool IsEnded(string code) =>
        code is not null && _tombstones.TryGetValue(code, out var until) && until > _clock.UtcNow;

    /// <summary><see cref="IsEnded"/>, or another replica marked the code ended (then remembered locally too).</summary>
    public async Task<bool> IsEndedAnywhereAsync(string code, CancellationToken ct)
    {
        if (code is null)
            return false;
        if (IsEnded(code))
            return true;
        if (await _lease.EndedForAsync(code, ct).ConfigureAwait(false) is not { } left)
            return false;
        _tombstones[code] = _clock.UtcNow + left;
        return true;
    }

    public int Count => _rooms.Count;

    /// <summary>Restores in flight (diagnostics, tests).</summary>
    public int RestoringCount => _restoring.Count;

    /// <summary>Called from the room loop after its last command: remove, tombstone, keep the frozen class report
    /// (if any), delete the Redis keys in the background once the last snapshot write settled (never blocks the
    /// loop).</summary>
    public void RoomClosed(RoomClosure closure)
    {
        ArgumentNullException.ThrowIfNull(closure);
        var code = closure.Code;
        PruneReports();
        DateTimeOffset? frozenUntil = null;
        if (closure.Report is { } report && closure.HostTokenHash is { } hash)
        {
            var until = _clock.UtcNow.AddMinutes(_options.EndedLingerMinutes);
            _reports[code] = new FrozenReport(report, hash, until);
            frozenUntil = until;
        }
        // Tombstone first, then remove: a lookup in between must see 'ended', never "no room" (which would restore
        // the closed room from its not-yet-deleted snapshot and keep its player data alive).
        var endedUntil = _rooms.TryGetValue(code, out var entry)
            ? entry.ExpiresAt
            : _clock.UtcNow.AddMinutes(_options.RoomTtlMinutes);
        _tombstones[code] = endedUntil;
        _rooms.TryRemove(code, out _);
        _logger.LogInformation("Room {Code} closed ({Rooms} live)", code, _rooms.Count);
        _ = Task.Run(() => ForgetAsync(code, closure.SnapshotsSettled, endedUntil, frozenUntil));
    }

    /// <summary>The lease moved to another replica (Redis partition): drop the local room without deleting anything
    /// in Redis (its late snapshot writes are fenced off by the owner key). True when a room was dropped.</summary>
    public bool Evict(string code)
    {
        if (code is null || !_rooms.TryRemove(code, out var entry))
            return false;
        _logger.LogWarning("Room {Code} evicted: another replica owns it now ({Rooms} live)", code, _rooms.Count);
        _ = Task.Run(async () =>
        {
            try
            {
                await entry.Room.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Room {Code}: dispose after eviction failed ({ErrorType})", code, ex.GetType().Name);
            }
        });
        return true;
    }

    /// <summary>Graceful shutdown (SIGTERM): no new rooms or restores, then every room is disposed (its loop stops
    /// and the latest state is written to the snapshot store), then its lease is released so another replica can
    /// restore it at once. Leases kept for frozen reports are released too (those reports end with this process).
    /// Returns the released room codes.</summary>
    public async Task<IReadOnlyList<string>> ShutdownAsync(CancellationToken ct)
    {
        _stopping = true;
        var released = new ConcurrentBag<string>();
        await Task.WhenAll(_rooms.Keys.ToList().Select(async code =>
        {
            if (!_rooms.TryRemove(code, out var entry))
                return;
            try
            {
                await entry.Room.DisposeAsync().AsTask().WaitAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Room {Code}: final snapshot failed ({ErrorType})", code, ex.GetType().Name);
            }
            await _lease.ReleaseAsync(code, CancellationToken.None).ConfigureAwait(false);
            released.Add(code);
        })).ConfigureAwait(false);
        foreach (var code in _reports.Keys)
            await _lease.ReleaseAsync(code, CancellationToken.None).ConfigureAwait(false);
        await _shutdown.CancelAsync().ConfigureAwait(false);
        _logger.LogInformation("Rooms handed off at shutdown: {Rooms}", released.Count);
        return [.. released];
    }

    /// <summary>App shutdown: dispose every room (snapshots stay in Redis).</summary>
    public async ValueTask DisposeAsync()
    {
        _stopping = true;
        foreach (var code in _rooms.Keys.ToList())
        {
            if (_rooms.TryRemove(code, out var entry))
                await entry.Room.DisposeAsync().ConfigureAwait(false);
        }
        try
        {
            await _shutdown.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task<RoomLookup> RestoreAsync(string code)
    {
        if (_stopping)
            return RoomLookup.Elsewhere; // shutting down: another replica restores it
        var acquired = false;
        var keep = false;
        try
        {
            if (await IsEndedAnywhereAsync(code, CancellationToken.None).ConfigureAwait(false))
                return RoomLookup.Missing;
            if (!await _lease.TryAcquireAsync(code, CancellationToken.None).ConfigureAwait(false))
                return RoomLookup.Elsewhere; // another replica holds the lease (or Redis could not say)
            acquired = true;
            var json = await _snapshots.LoadAsync(code, CancellationToken.None).ConfigureAwait(false);
            if (json is null)
                return RoomLookup.Missing;

            var state = RoomStateJson.Deserialize(json);
            if (state.Code != code)
            {
                _logger.LogWarning("Room {Code}: snapshot belongs to another code; ignored", code);
                return RoomLookup.Missing;
            }
            if (state.ExpiresAt <= _clock.UtcNow)
            {
                await _snapshots.DeleteAsync(code, CancellationToken.None).ConfigureAwait(false);
                return RoomLookup.Missing;
            }

            var content = await _content.GetAsync(CancellationToken.None).ConfigureAwait(false);
            var room = _factory.Create(state, content, this);
            var entry = new Entry(room, state.ExpiresAt);
            if (IsEnded(code))
                return RoomLookup.Missing;
            if (!_rooms.TryAdd(code, entry))
            {
                // Another local instance of the code holds the same lease: keep it.
                keep = true;
                return new RoomLookup(TryGet(code), false);
            }
            if (IsEnded(code))
            {
                // Closed while restoring: never resurrect it (the room was never started).
                _rooms.TryRemove(KeyValuePair.Create(code, entry));
                return RoomLookup.Missing;
            }
            room.Start();
            keep = true;
            _logger.LogInformation("Room {Code} restored from snapshot ({Rooms} live)", code, _rooms.Count);
            return new RoomLookup(room, false);
        }
        catch (Exception ex)
        {
            // Corrupt/incompatible snapshot or content failure: the room counts as gone. Type only (rule 6).
            _logger.LogWarning("Room {Code}: restore failed ({ErrorType})", code, ex.GetType().Name);
            return RoomLookup.Missing;
        }
        finally
        {
            // Nothing to run here: don't sit on the lease (another replica may have a newer claim to it).
            if (acquired && !keep && !_rooms.ContainsKey(code) && !_reports.ContainsKey(code))
                await _lease.ReleaseAsync(code, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task ForgetAsync(string code, Task snapshotsSettled, DateTimeOffset endedUntil, DateTimeOffset? frozenUntil)
    {
        try
        {
            try
            {
                await snapshotsSettled.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The writer logs its own failures; delete regardless.
            }
            await _snapshots.DeleteAsync(code, CancellationToken.None).ConfigureAwait(false);
            await _lease.MarkEndedAsync(code, endedUntil, CancellationToken.None).ConfigureAwait(false);
            if (frozenUntil is { } until)
            {
                // Keep the lease while the frozen report is served from this process: other replicas forward
                // GET …/report here. Shutdown releases it early.
                var wait = until - _clock.UtcNow;
                if (wait > TimeSpan.Zero)
                {
                    try
                    {
                        await Task.Delay(wait, _shutdown.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
            await _lease.ReleaseAsync(code, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Room {Code}: cleanup failed ({ErrorType})", code, ex.GetType().Name);
        }
    }

    private void PruneTombstones()
    {
        var now = _clock.UtcNow;
        foreach (var (code, until) in _tombstones)
        {
            if (until <= now)
                _tombstones.TryRemove(KeyValuePair.Create(code, until));
        }
    }

    private void PruneReports()
    {
        var now = _clock.UtcNow;
        foreach (var (code, frozen) in _reports)
        {
            if (frozen.Until <= now)
                _reports.TryRemove(KeyValuePair.Create(code, frozen));
        }
    }

    private string JoinUrl(string code) => $"{_options.PublicBaseUrl.TrimEnd('/')}/play/{code}";

    private sealed record Entry(Room Room, DateTimeOffset ExpiresAt);

    /// <summary>Class aggregates only (no names, ids or per-player data): allowed to outlive the room.</summary>
    private sealed record FrozenReport(Report Report, string HostTokenHash, DateTimeOffset Until);
}

/// <summary>Result of <see cref="RoomRegistry.LookupAsync"/>: the local room, or a miss; <paramref name="OwnedElsewhere"/>
/// marks a miss because another replica holds the room's lease (forward there), not because the room is gone.</summary>
public readonly record struct RoomLookup(Room? Room, bool OwnedElsewhere)
{
    public static readonly RoomLookup Missing = new(null, false);
    public static readonly RoomLookup Elsewhere = new(null, true);
}

/// <summary>Game:MaxRooms reached: POST /api/rooms answers 503 'unavailable'.</summary>
public sealed class RoomLimitException() : Exception("Room limit reached.");
