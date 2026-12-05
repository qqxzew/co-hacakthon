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
/// (→ 'roomEnded' instead of 'roomNotFound', kept until the room's ExpiresAt). Single replica in steps 3–6:
/// <see cref="IRoomLease"/> and <see cref="ICommandBus"/> are no-ops, but restore-from-snapshot is real.
/// Logs carry room codes and counts only.
/// </summary>
public sealed class RoomRegistry : IRoomLifetime, IAsyncDisposable
{
    private const int MaxCodeAttempts = 50;

    private readonly ConcurrentDictionary<string, Entry> _rooms = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _tombstones = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<Task<Room?>>> _restoring = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, FrozenReport> _reports = new(StringComparer.Ordinal);
    private readonly IRoomFactory _factory;
    private readonly IContentCatalog _content;
    private readonly ISnapshotStore _snapshots;
    private readonly IRoomLease _lease;
    private readonly IClock _clock;
    private readonly GameOptions _options;
    private readonly ILogger<RoomRegistry> _logger;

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

    /// <summary>New code (unique locally and in the snapshot store), tokens, RoomStateFactory.New, content snapshot,
    /// factory.Create(…, this), Start, first snapshot. Returns the contract response (joinUrl from
    /// Game:PublicBaseUrl).</summary>
    public async Task<RoomCreated> CreateAsync(CreateRoom request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        PruneTombstones();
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
    public async Task<Room?> GetOrRestoreAsync(string code, CancellationToken ct)
    {
        if (TryGet(code) is { } live)
            return live;
        if (code is null || IsEnded(code))
            return null;

        // The restore removes its own entry when it finishes (also when every waiter gave up): misses are not
        // cached, hits are in _rooms by then, and nothing keeps a closed room's state reachable from here.
        Lazy<Task<Room?>>? mine = null;
        mine = new Lazy<Task<Room?>>(() => RestoreAndForgetAsync(code, mine!));
        var restore = _restoring.GetOrAdd(code, mine);
        return await restore.Value.WaitAsync(ct).ConfigureAwait(false);
    }

    private async Task<Room?> RestoreAndForgetAsync(string code, Lazy<Task<Room?>> self)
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

    /// <summary>The code belonged to a room that has closed ('roomEnded').</summary>
    public bool IsEnded(string code) =>
        code is not null && _tombstones.TryGetValue(code, out var until) && until > _clock.UtcNow;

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
        if (closure.Report is { } report && closure.HostTokenHash is { } hash)
            _reports[code] = new FrozenReport(report, hash, _clock.UtcNow.AddMinutes(_options.EndedLingerMinutes));
        // Tombstone first, then remove: a lookup in between must see 'ended', never "no room" (which would restore
        // the closed room from its not-yet-deleted snapshot and keep its player data alive).
        _tombstones[code] = _rooms.TryGetValue(code, out var entry)
            ? entry.ExpiresAt
            : _clock.UtcNow.AddMinutes(_options.RoomTtlMinutes);
        _rooms.TryRemove(code, out _);
        _logger.LogInformation("Room {Code} closed ({Rooms} live)", code, _rooms.Count);
        _ = Task.Run(() => ForgetAsync(code, closure.SnapshotsSettled));
    }

    /// <summary>App shutdown: dispose every room (snapshots stay in Redis).</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var code in _rooms.Keys.ToList())
        {
            if (_rooms.TryRemove(code, out var entry))
                await entry.Room.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<Room?> RestoreAsync(string code)
    {
        try
        {
            if (!await _lease.TryAcquireAsync(code, CancellationToken.None).ConfigureAwait(false))
                return null;
            var json = await _snapshots.LoadAsync(code, CancellationToken.None).ConfigureAwait(false);
            if (json is null)
                return null;

            var state = RoomStateJson.Deserialize(json);
            if (state.Code != code)
            {
                _logger.LogWarning("Room {Code}: snapshot belongs to another code; ignored", code);
                return null;
            }
            if (state.ExpiresAt <= _clock.UtcNow)
            {
                await _snapshots.DeleteAsync(code, CancellationToken.None).ConfigureAwait(false);
                return null;
            }

            var content = await _content.GetAsync(CancellationToken.None).ConfigureAwait(false);
            var room = _factory.Create(state, content, this);
            var entry = new Entry(room, state.ExpiresAt);
            if (IsEnded(code))
                return null;
            if (!_rooms.TryAdd(code, entry))
                return TryGet(code);
            if (IsEnded(code))
            {
                // Closed while restoring: never resurrect it (the room was never started).
                _rooms.TryRemove(KeyValuePair.Create(code, entry));
                return null;
            }
            room.Start();
            _logger.LogInformation("Room {Code} restored from snapshot ({Rooms} live)", code, _rooms.Count);
            return room;
        }
        catch (Exception ex)
        {
            // Corrupt/incompatible snapshot or content failure: the room counts as gone. Type only (rule 6).
            _logger.LogWarning("Room {Code}: restore failed ({ErrorType})", code, ex.GetType().Name);
            return null;
        }
    }

    private async Task ForgetAsync(string code, Task snapshotsSettled)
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

/// <summary>Game:MaxRooms reached: POST /api/rooms answers 503 'unavailable'.</summary>
public sealed class RoomLimitException() : Exception("Room limit reached.");
