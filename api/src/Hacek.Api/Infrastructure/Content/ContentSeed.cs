// Owner: content. The on-disk shape of content/*.json and a loader that reads every file strictly
// (HacekJson: unknown keys, missing keys and wrong types are errors). Approval and validity are not
// filtered here; ContentValidation and the catalogs/seeder decide what is used.

using System.Text.Json;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Faq;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Infrastructure.Content;

/// <summary>content/scenarios/*.json: the admin ScenarioInput plus the seed approval flag.</summary>
public sealed record ScenarioFile : ScenarioInput
{
    public required bool Approved { get; init; }
}

/// <summary>content/articles/*.json: ArticleInput plus the seed approval flag (no updatedAt in files).</summary>
public sealed record ArticleFile : ArticleInput
{
    public required bool Approved { get; init; }
}

/// <summary>An entry of content/stats.json.</summary>
public sealed record StatFile : Stat
{
    public required bool Approved { get; init; }
}

/// <summary>An entry of content/news.json (contract NewsItem + approval).</summary>
public sealed record NewsFile
{
    public required string Id { get; init; }
    public required DateOnly PublishedAt { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required World? World { get; init; }
    public required Trigger? Trick { get; init; }
    public required string SourceUrl { get; init; }
    public required string SourceName { get; init; }
    public required bool Approved { get; init; }
}

/// <summary>An entry of content/faq.json (contract FaqItem + approval).</summary>
public sealed record FaqFile
{
    public required string Id { get; init; }
    public required FaqAudience Audience { get; init; }
    public required int Order { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
    public required bool Approved { get; init; }
}

public sealed record SkinFile(string Id, string Label, bool Default = false);

public sealed record AnimalFile(string Id, string Label);

public sealed record BrandsFile(IReadOnlyList<BrandDef> Brands, string? Comment = null);

public sealed record AvatarsFile(
    IReadOnlyList<SkinFile> Skins,
    IReadOnlyList<AnimalFile> Animals,
    IReadOnlyList<CosmeticEntry> Cosmetics,
    string? Comment = null);

public sealed record StatsFile(IReadOnlyList<StatFile> Stats, string? Comment = null);

public sealed record NewsListFile(IReadOnlyList<NewsFile> News, string? Comment = null);

public sealed record FaqListFile(IReadOnlyList<FaqFile> Faq, string? Comment = null);

/// <summary>An article file with the time its file was last written (Article.updatedAt for the JSON source).</summary>
public sealed record SeedArticle(ArticleFile File, DateTimeOffset UpdatedAt);

/// <summary>Everything in the content/ folder, as written (approved or not, valid or not).
/// Scenarios and articles are in file-name order; list files keep their order.</summary>
public sealed class ContentSeed
{
    public required string Directory { get; init; }
    public required IReadOnlyList<BrandDef> Brands { get; init; }
    public required AvatarsFile Avatars { get; init; }
    public required IReadOnlyList<ScenarioFile> Scenarios { get; init; }
    public required IReadOnlyList<SeedArticle> Articles { get; init; }
    public required IReadOnlyList<StatFile> Stats { get; init; }
    public required IReadOnlyList<NewsFile> News { get; init; }
    public required IReadOnlyList<FaqFile> Faq { get; init; }

    public const string BrandsFileName = "brands.json";
    public const string AvatarsFileName = "avatars.json";
    public const string StatsFileName = "stats.json";
    public const string NewsFileName = "news.json";
    public const string FaqFileName = "faq.json";
    public const string ScenariosFolder = "scenarios";
    public const string ArticlesFolder = "articles";

    /// <summary>Reads every seed file. A missing or malformed file is a deployment error:
    /// <see cref="InvalidDataException"/> naming the file (never its content).</summary>
    public static ContentSeed Load(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (!System.IO.Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Content directory '{directory}' does not exist.");

        return new ContentSeed
        {
            Directory = directory,
            Brands = Read<BrandsFile>(directory, BrandsFileName).Brands,
            Avatars = Read<AvatarsFile>(directory, AvatarsFileName),
            Scenarios = [.. Files(directory, ScenariosFolder).Select(f => Read<ScenarioFile>(directory, f))],
            Articles = [.. Files(directory, ArticlesFolder).Select(f => new SeedArticle(
                Read<ArticleFile>(directory, f), LastWrite(Path.Combine(directory, f))))],
            Stats = Read<StatsFile>(directory, StatsFileName).Stats,
            News = Read<NewsListFile>(directory, NewsFileName).News,
            Faq = Read<FaqListFile>(directory, FaqFileName).Faq,
        };
    }

    /// <summary>Relative paths of *.json in a sub folder, ordinal order (deterministic).</summary>
    private static IEnumerable<string> Files(string directory, string folder)
    {
        var path = Path.Combine(directory, folder);
        if (!System.IO.Directory.Exists(path))
            throw new InvalidDataException($"Content folder '{folder}' is missing.");
        return System.IO.Directory.EnumerateFiles(path, "*.json")
            .Select(f => Path.Combine(folder, Path.GetFileName(f)))
            .OrderBy(f => f, StringComparer.Ordinal);
    }

    private static T Read<T>(string directory, string relativePath) where T : class
    {
        var path = Path.Combine(directory, relativePath);
        if (!File.Exists(path))
            throw new InvalidDataException($"Content file '{relativePath}' is missing.");
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, HacekJson.Options)
                   ?? throw new InvalidDataException($"Content file '{relativePath}' is empty.");
        }
        catch (JsonException ex)
        {
            // JsonException messages carry the JSON path and position, not values.
            throw new InvalidDataException($"Content file '{relativePath}' is invalid: {ex.Message}", ex);
        }
    }

    /// <summary>UTC, truncated to milliseconds (the contract Iso precision).</summary>
    private static DateTimeOffset LastWrite(string path)
    {
        var utc = File.GetLastWriteTimeUtc(path);
        return new DateTimeOffset(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
    }
}
