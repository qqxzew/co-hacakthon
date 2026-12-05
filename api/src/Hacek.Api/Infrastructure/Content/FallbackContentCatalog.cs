// Owner: content.

using Hacek.Api.Infrastructure.Time;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>Production catalog: DB (with <see cref="ContentOptions.DbTimeoutMs"/>), JSON when the DB fails or
/// has no approved scenarios yet. Caches the snapshot for <see cref="ContentOptions.CacheSeconds"/> (the JSON
/// fallback too, so a down database costs at most one timeout per cache period). One load at a time.</summary>
public sealed class FallbackContentCatalog : IContentCatalog
{
    private readonly IContentCatalog _db;
    private readonly JsonContentCatalog _json;
    private readonly ContentOptions _options;
    private readonly IClock _clock;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Cached? _cached;
    private int _generation;

    private sealed record Cached(ContentSnapshot Snapshot, DateTimeOffset ExpiresAt);

    public FallbackContentCatalog(DbContentCatalog db, JsonContentCatalog json, IOptions<ContentOptions>? options = null,
        IClock? clock = null, ILogger<FallbackContentCatalog>? logger = null)
        : this((IContentCatalog)db, json, options, clock, logger)
    {
    }

    /// <summary>Any primary catalog (tests use fakes).</summary>
    internal FallbackContentCatalog(IContentCatalog db, JsonContentCatalog json, IOptions<ContentOptions>? options,
        IClock? clock, ILogger<FallbackContentCatalog>? logger)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(json);
        _db = db;
        _json = json;
        _options = options?.Value ?? new ContentOptions();
        _clock = clock ?? new SystemClock();
        _logger = logger ?? NullLogger<FallbackContentCatalog>.Instance;
    }

    /// <summary>For tests: a catalog over an arbitrary primary source.</summary>
    public static FallbackContentCatalog Over(IContentCatalog primary, JsonContentCatalog json, ContentOptions options, IClock clock) =>
        new(primary, json, Options.Create(options), clock, null);

    public async ValueTask<ContentSnapshot> GetAsync(CancellationToken ct)
    {
        if (TryCached() is { } hit)
            return hit;

        await _gate.WaitAsync(ct);
        try
        {
            if (TryCached() is { } again)
                return again;

            var generation = Volatile.Read(ref _generation);
            var snapshot = await LoadAsync(ct);
            // An Invalidate() during the load means the result may be stale: return it, don't cache it.
            if (_options.CacheSeconds > 0 && generation == Volatile.Read(ref _generation))
                Volatile.Write(ref _cached, new Cached(snapshot, _clock.UtcNow.AddSeconds(_options.CacheSeconds)));
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Invalidate()
    {
        Interlocked.Increment(ref _generation);
        Volatile.Write(ref _cached, null);
        _db.Invalidate();
        _json.Invalidate();
    }

    private ContentSnapshot? TryCached()
    {
        var cached = Volatile.Read(ref _cached);
        return cached is not null && _clock.UtcNow < cached.ExpiresAt ? cached.Snapshot : null;
    }

    private async Task<ContentSnapshot> LoadAsync(CancellationToken ct)
    {
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1, _options.DbTimeoutMs)));
            try
            {
                var snapshot = await _db.GetAsync(timeout.Token);
                if (snapshot.Scenarios.Count > 0)
                    return snapshot;
                _logger.LogWarning("Content database has no approved scenarios; using the JSON seed");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning("Content database timed out after {TimeoutMs} ms; using the JSON seed", _options.DbTimeoutMs);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Type only: provider messages can carry hosts and SQL.
                _logger.LogWarning("Content database unavailable ({ErrorType}); using the JSON seed", ex.GetType().Name);
            }
        }
        return await _json.GetAsync(ct);
    }
}
