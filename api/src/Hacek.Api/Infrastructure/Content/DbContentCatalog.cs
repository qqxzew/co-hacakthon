// Owner: content.

using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>Approved scenarios, brands, stats, articles from Postgres (a fresh DbContext per load via a scope).
/// avatars.json, news.json and faq.json come from the JSON seed until they have tables.
/// Not cached (the <see cref="FallbackContentCatalog"/> caches); DB errors propagate to the caller.</summary>
public sealed class DbContentCatalog : IContentCatalog
{
    private readonly IServiceScopeFactory _scopes;
    private readonly JsonContentCatalog _json;
    private readonly IClock _clock;
    private readonly ILogger _logger;

    public DbContentCatalog(IServiceScopeFactory scopes, JsonContentCatalog json, IClock? clock = null, ILogger<DbContentCatalog>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(json);
        _scopes = scopes;
        _json = json;
        _clock = clock ?? new SystemClock();
        _logger = logger ?? NullLogger<DbContentCatalog>.Instance;
    }

    public async ValueTask<ContentSnapshot> GetAsync(CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HacekDbContext>();

        var scenarioRows = await db.Scenarios.AsNoTracking().Where(x => x.Approved).OrderBy(x => x.Id).ToListAsync(ct);
        var brandRows = await db.Brands.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
        var statRows = await db.Stats.AsNoTracking().Where(x => x.Approved).ToListAsync(ct);
        var articleRows = await db.Articles.AsNoTracking().Where(x => x.Approved).OrderBy(x => x.Slug).ToListAsync(ct);

        var json = await _json.GetAsync(ct);

        // Stats keep the seed file order (RevealHost shows the first two); stats added by the admin follow by id.
        var seedOrder = json.Stats.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i, StringComparer.Ordinal);
        statRows = [.. statRows
            .OrderBy(s => seedOrder.TryGetValue(s.Id, out var i) ? i : int.MaxValue)
            .ThenBy(s => s.Id, StringComparer.Ordinal)];

        return new ContentSnapshot
        {
            Scenarios = MapAll(scenarioRows, r => r.Id, ContentMapping.ToDef),
            // Brands have no approval; before the seeder ran the table may be empty → brands.json.
            Brands = brandRows.Count > 0 ? MapAll(brandRows, r => r.Id, ContentMapping.ToDef) : json.Brands,
            Avatars = json.Avatars,
            Stats = MapAll(statRows, r => r.Id, ContentMapping.ToDef),
            Articles = MapAll(articleRows, r => r.Slug, ContentMapping.ToArticle),
            News = json.News,
            Faq = json.Faq,
            Source = "db",
            LoadedAt = _clock.UtcNow,
        };
    }

    /// <summary>Nothing to drop: every <see cref="GetAsync"/> reads the database.</summary>
    public void Invalidate()
    {
    }

    /// <summary>A row whose stored JSON or enum no longer parses is skipped (logged by id), not fatal.</summary>
    private IReadOnlyList<TOut> MapAll<TRow, TOut>(List<TRow> rows, Func<TRow, string> id, Func<TRow, TOut> map)
    {
        var result = new List<TOut>(rows.Count);
        foreach (var row in rows)
        {
            try
            {
                result.Add(map(row));
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
            {
                _logger.LogWarning("Content row skipped: {Type} {Id} ({ErrorType})", typeof(TRow).Name, id(row), ex.GetType().Name);
            }
        }
        return result;
    }
}
