// Owner: content.

using Hacek.Api.Infrastructure.Time;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>Reads content/*.json directly (scenarios/*.json, articles/*.json, brands.json, avatars.json,
/// stats.json, news.json, faq.json); keeps only approved items. Used by tests and as the DB fallback.
/// Files are read once and cached until <see cref="Invalidate"/>. Items failing
/// <see cref="ContentValidation"/> are left out (and logged by id); a missing or malformed file throws.</summary>
public sealed class JsonContentCatalog : IContentCatalog
{
    private readonly ILogger _logger;
    private readonly IClock _clock;
    private readonly Lock _gate = new();
    private Loaded? _loaded;

    private sealed record Loaded(ContentSeed Seed, ContentReport Report, ContentSnapshot Snapshot);

    public JsonContentCatalog(string contentDirectory, ILogger<JsonContentCatalog>? logger = null, IClock? clock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentDirectory);
        Directory = Path.GetFullPath(contentDirectory);
        _logger = logger ?? NullLogger<JsonContentCatalog>.Instance;
        _clock = clock ?? new SystemClock();
    }

    /// <summary>Absolute path of the content folder.</summary>
    public string Directory { get; }

    /// <summary>Every seed item as written (the seeder inserts from this).</summary>
    public ContentSeed Seed => Load().Seed;

    /// <summary>Validation of <see cref="Seed"/>.</summary>
    public ContentReport Report => Load().Report;

    /// <summary>Resolves <see cref="ContentOptions.Directory"/> (else <see cref="ContentOptions.Path"/>, else the upward
    /// search) to an absolute path.</summary>
    public static string ResolveDirectory(ContentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var setting = !string.IsNullOrWhiteSpace(options.Directory) ? options.Directory : options.Path;
        if (!string.IsNullOrWhiteSpace(setting))
        {
            var configured = Path.GetFullPath(setting);
            return System.IO.Directory.Exists(configured)
                ? configured
                : throw new DirectoryNotFoundException($"Content:Directory '{configured}' does not exist.");
        }

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "content");
            if (File.Exists(Path.Combine(candidate, ContentSeed.BrandsFileName)))
                return candidate;
        }
        throw new DirectoryNotFoundException(
            "No content folder with brands.json found above the app directory; set Content:Directory.");
    }

    public ValueTask<ContentSnapshot> GetAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Load().Snapshot);
    }

    public void Invalidate()
    {
        lock (_gate)
            _loaded = null;
    }

    private Loaded Load()
    {
        var loaded = Volatile.Read(ref _loaded);
        if (loaded is not null)
            return loaded;
        lock (_gate)
        {
            if (_loaded is not null)
                return _loaded;
            var seed = ContentSeed.Load(Directory);
            var report = ContentValidation.Validate(seed);
            foreach (var issue in report.Issues)
                _logger.LogWarning("Content seed item skipped: {Kind} {Id} ({Field})", issue.Kind, issue.Id, issue.Field);
            loaded = new Loaded(seed, report, BuildSnapshot(seed, report, _clock.UtcNow));
            Volatile.Write(ref _loaded, loaded);
            return loaded;
        }
    }

    /// <summary>Approved and valid items only. Scenarios in Id order, articles in slug order, stats, news and
    /// FAQ in file order (RevealHost shows the first stats).</summary>
    public static ContentSnapshot BuildSnapshot(ContentSeed seed, ContentReport report, DateTimeOffset loadedAt)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(report);
        return new ContentSnapshot
        {
            Scenarios = [.. seed.Scenarios
                .Where(s => s.Approved && report.IsValid(ContentKind.Scenario, s.Id))
                .OrderBy(s => s.Id, StringComparer.Ordinal)
                .Select(ContentMapping.ToDef)],
            Brands = [.. seed.Brands.Where(b => report.IsValid(ContentKind.Brand, b.Id)).Select(ContentMapping.Copy)],
            Avatars = ContentMapping.ToAvatars(seed.Avatars),
            Stats = [.. seed.Stats.Where(s => s.Approved && report.IsValid(ContentKind.Stat, s.Id)).Select(s => ContentMapping.ToDef(s))],
            Articles = [.. seed.Articles
                .Where(a => a.File.Approved && report.IsValid(ContentKind.Article, a.File.Slug))
                .OrderBy(a => a.File.Slug, StringComparer.Ordinal)
                .Select(a => ContentMapping.ToArticle(a.File, a.UpdatedAt))],
            News = [.. seed.News.Where(n => n.Approved && report.IsValid(ContentKind.News, n.Id)).Select(ContentMapping.ToNews)],
            Faq = [.. seed.Faq.Where(f => f.Approved && report.IsValid(ContentKind.Faq, f.Id)).Select(ContentMapping.ToFaq)],
            Source = "json",
            LoadedAt = loadedAt,
        };
    }
}
