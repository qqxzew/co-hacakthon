// Owner: content. The in-memory, immutable content the game and portal read. Pure records, no EF, no
// ASP.NET: the game domain (Rounds, Probes, Reveal) depends on these and nothing else from content.

using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Faq;
using Hacek.Api.Features.News;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>An approved quiz scenario with its game metadata (content/scenarios/*.json, Postgres "scenarios").
/// Same fields as the admin contract ScenarioInput.</summary>
public sealed record ScenarioDef(
    string Id,
    bool IsScam,
    Trigger? Trigger,
    World World,
    int Level,
    IReadOnlyList<ScenarioKind> Kinds,
    IReadOnlyList<string> FlagZoneIds,
    IReadOnlyList<Option>? Options,
    string? CorrectOptionId,
    Breakdown? Breakdown,
    Scenario Scenario);

/// <summary>A fake parody brand (content/brands.json).</summary>
public sealed record BrandDef(
    string Id,
    string Name,
    string ParodyOf,
    string Domain,
    IReadOnlyList<string> FakeDomains,
    string? Currency = null,
    string? Premium = null);

public sealed record AvatarEntry(string Id, string Label, bool IsDefault);

public sealed record CosmeticEntry(string Id, string Label, string AwardedFor);

/// <summary>content/avatars.json: skins, animals, cosmetics/badges.</summary>
public sealed record AvatarCatalog(
    IReadOnlyList<AvatarEntry> Skins,
    IReadOnlyList<AvatarEntry> Animals,
    IReadOnlyList<CosmeticEntry> Cosmetics)
{
    public bool IsSkin(string id) => Skins.Any(s => s.Id == id);
    public bool IsAnimal(string id) => Animals.Any(a => a.Id == id);
    public IReadOnlyList<AvatarEntry> DefaultSkins => [.. Skins.Where(s => s.IsDefault)];
}

/// <summary>A sourced statistic (content/stats.json).</summary>
public sealed record StatDef(string Id, string Value, string Label, string SourceUrl);

/// <summary>Exact filter over approved scenarios. Null fields don't filter. Relaxation (when nothing matches)
/// is the caller's job (RoundBuilder, ARCHITECTURE.md "Content selection").</summary>
public sealed record ScenarioQuery(
    ScenarioKind Kind,
    World? World = null,
    Trigger? Trigger = null,
    int? Level = null,
    bool? IsScam = null,
    IReadOnlySet<string>? ExcludeIds = null);

/// <summary>One consistent, immutable view of all approved content. A room keeps the snapshot it was created
/// (or restored) with for its whole life, so content edits never change a running lesson.</summary>
public sealed class ContentSnapshot
{
    public required IReadOnlyList<ScenarioDef> Scenarios { get; init; }
    public required IReadOnlyList<BrandDef> Brands { get; init; }
    public required AvatarCatalog Avatars { get; init; }
    public required IReadOnlyList<StatDef> Stats { get; init; }
    public required IReadOnlyList<Article> Articles { get; init; }
    public required IReadOnlyList<NewsItem> News { get; init; }
    public required IReadOnlyList<FaqItem> Faq { get; init; }
    /// <summary>"db" or "json" (diagnostics only).</summary>
    public required string Source { get; init; }
    public required DateTimeOffset LoadedAt { get; init; }

    // Lookup indexes, built on first use. The snapshot is immutable, so a benign race only builds twice.
    private ScenarioDef[]? _scenariosById;
    private Dictionary<string, ScenarioDef>? _scenarioIndex;
    private Dictionary<string, BrandDef>? _brandIndex;

    /// <summary>Approved scenarios matching every non-null field of the query, in Id order (deterministic).</summary>
    public IReadOnlyList<ScenarioDef> Find(ScenarioQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var sorted = _scenariosById ??= [.. Scenarios.OrderBy(s => s.Id, StringComparer.Ordinal)];
        var result = new List<ScenarioDef>();
        foreach (var s in sorted)
        {
            if (!s.Kinds.Contains(query.Kind))
                continue;
            if (query.World is { } world && s.World != world)
                continue;
            if (query.Trigger is { } trigger && s.Trigger != trigger)
                continue;
            if (query.Level is { } level && s.Level != level)
                continue;
            if (query.IsScam is { } isScam && s.IsScam != isScam)
                continue;
            if (query.ExcludeIds is { } exclude && exclude.Contains(s.Id))
                continue;
            result.Add(s);
        }
        return result;
    }

    public ScenarioDef? ScenarioById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var index = _scenarioIndex ??= BuildIndex(Scenarios, s => s.Id, StringComparer.Ordinal);
        return index.GetValueOrDefault(id);
    }

    /// <summary>By brand <c>name</c> (Scenario.brand holds the name, e.g. "Wearly"), case-insensitive.</summary>
    public BrandDef? BrandByName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var index = _brandIndex ??= BuildIndex(Brands, b => b.Name, StringComparer.OrdinalIgnoreCase);
        return index.GetValueOrDefault(name);
    }

    /// <summary>First item wins on duplicate keys (loaders already drop duplicates).</summary>
    private static Dictionary<string, T> BuildIndex<T>(IReadOnlyList<T> items, Func<T, string> key, StringComparer comparer)
    {
        var index = new Dictionary<string, T>(items.Count, comparer);
        foreach (var item in items)
            index.TryAdd(key(item), item);
        return index;
    }
}
