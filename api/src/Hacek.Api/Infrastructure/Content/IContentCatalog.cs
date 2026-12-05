// Owner: content.

namespace Hacek.Api.Infrastructure.Content;

/// <summary>
/// Source of approved content. Registered as a singleton (<see cref="FallbackContentCatalog"/> in production:
/// Postgres first, content/*.json when the DB is down or empty; <see cref="JsonContentCatalog"/> in tests).
/// Snapshots are cached (Content:CacheSeconds) and immutable.
/// </summary>
public interface IContentCatalog
{
    /// <summary>The current snapshot. Never throws for DB problems (falls back to JSON); throws only if the
    /// JSON seed itself is missing or invalid (a deployment error).</summary>
    ValueTask<ContentSnapshot> GetAsync(CancellationToken ct);

    /// <summary>Drop the cache (admin approve/edit, step 10).</summary>
    void Invalidate();
}
