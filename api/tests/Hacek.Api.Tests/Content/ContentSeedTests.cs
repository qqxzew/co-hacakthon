using System.Text.Json;
using Hacek.Api.Infrastructure.Content;

namespace Hacek.Api.Tests.Content;

/// <summary>The repo content/ folder: every file loads strictly, passes validation, and the JSON catalog
/// serves exactly the approved items.</summary>
public sealed class ContentSeedTests
{
    [Fact]
    public void Every_content_file_loads_strictly()
    {
        var seed = ContentTestData.RepoSeed;
        var dir = ContentTestData.RepoContentDirectory;

        Assert.Equal(Directory.GetFiles(Path.Combine(dir, "scenarios"), "*.json").Length, seed.Scenarios.Count);
        Assert.Equal(Directory.GetFiles(Path.Combine(dir, "articles"), "*.json").Length, seed.Articles.Count);
        Assert.NotEmpty(seed.Brands);
        Assert.NotEmpty(seed.Stats);
        Assert.NotEmpty(seed.News);
        Assert.NotEmpty(seed.Faq);
        Assert.NotEmpty(seed.Avatars.Skins);
    }

    [Fact]
    public void Every_content_item_passes_validation()
    {
        var report = ContentValidation.Validate(ContentTestData.RepoSeed);
        Assert.True(report.Issues.Count == 0, string.Join(Environment.NewLine, report.Issues));
    }

    [Fact]
    public void Scenario_ids_match_file_names()
    {
        var dir = Path.Combine(ContentTestData.RepoContentDirectory, "scenarios");
        var names = Directory.GetFiles(dir, "*.json").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal);
        Assert.Equal(names, ContentTestData.RepoSeed.Scenarios.Select(s => s.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Json_catalog_serves_exactly_the_approved_valid_items()
    {
        var dir = ContentTestData.RepoContentDirectory;
        var report = ContentValidation.Validate(ContentTestData.RepoSeed);
        var snapshot = await new JsonContentCatalog(dir).GetAsync(CancellationToken.None);

        HashSet<string> Expected(HashSet<string> approved, ContentKind kind) => [.. approved.Where(id => report.IsValid(kind, id))];

        Assert.Equal("json", snapshot.Source);
        Assert.Equal(Expected(ApprovedIn(Directory.GetFiles(Path.Combine(dir, "scenarios"), "*.json")), ContentKind.Scenario),
            snapshot.Scenarios.Select(s => s.Id).ToHashSet());
        Assert.Equal(Expected(ApprovedIn(Directory.GetFiles(Path.Combine(dir, "articles"), "*.json"), "slug"), ContentKind.Article),
            snapshot.Articles.Select(a => a.Slug).ToHashSet());
        Assert.Equal(Expected(ApprovedInList(Path.Combine(dir, "stats.json"), "stats"), ContentKind.Stat), snapshot.Stats.Select(s => s.Id).ToHashSet());
        Assert.Equal(Expected(ApprovedInList(Path.Combine(dir, "news.json"), "news"), ContentKind.News), snapshot.News.Select(s => s.Id).ToHashSet());
        Assert.Equal(Expected(ApprovedInList(Path.Combine(dir, "faq.json"), "faq"), ContentKind.Faq), snapshot.Faq.Select(s => s.Id).ToHashSet());
        Assert.Equal(ContentTestData.RepoSeed.Brands.Count(b => report.IsValid(ContentKind.Brand, b.Id)), snapshot.Brands.Count);
        Assert.NotEmpty(snapshot.Avatars.DefaultSkins);
    }

    [Fact]
    public async Task Json_catalog_covers_what_the_game_needs()
    {
        var snapshot = await new JsonContentCatalog(ContentTestData.RepoContentDirectory).GetAsync(CancellationToken.None);

        // Every trigger has a tapFlag scam; blitz has legit cards; every scenario brand resolves.
        foreach (var trigger in Enum.GetValues<Trigger>())
            Assert.NotEmpty(snapshot.Find(new ScenarioQuery(ScenarioKind.TapFlag, Trigger: trigger, IsScam: true)));
        Assert.NotEmpty(snapshot.Find(new ScenarioQuery(ScenarioKind.Blitz, IsScam: false)));
        foreach (var s in snapshot.Scenarios.Where(s => s.Scenario.Brand is not null))
            Assert.NotNull(snapshot.BrandByName(s.Scenario.Brand!));
        Assert.NotNull(snapshot.BrandByName("háček"));
    }

    [Fact]
    public async Task Json_catalog_caches_until_invalidated()
    {
        var catalog = new JsonContentCatalog(ContentTestData.RepoContentDirectory);
        var first = await catalog.GetAsync(CancellationToken.None);
        Assert.Same(first, await catalog.GetAsync(CancellationToken.None));
        catalog.Invalidate();
        Assert.NotSame(first, await catalog.GetAsync(CancellationToken.None));
    }

    [Fact]
    public void Missing_directory_or_file_is_a_deployment_error()
    {
        Assert.Throws<DirectoryNotFoundException>(() => JsonContentCatalog.ResolveDirectory(new ContentOptions { Directory = "/nonexistent/hacek-content" }));

        var dir = Directory.CreateTempSubdirectory("hacek-content-");
        try
        {
            var catalog = new JsonContentCatalog(dir.FullName);
            Assert.Throws<InvalidDataException>(() => catalog.Seed);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public void Malformed_file_names_the_file()
    {
        var dir = CopyRepoContent();
        try
        {
            File.WriteAllText(Path.Combine(dir, "stats.json"), """{ "stats": [ { "id": "x", "unknownKey": 1 } ] }""");
            var ex = Assert.Throws<InvalidDataException>(() => ContentSeed.Load(dir));
            Assert.Contains("stats.json", ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Unapproved_files_are_not_served()
    {
        var dir = CopyRepoContent();
        try
        {
            var path = Path.Combine(dir, "scenarios", "sc-easy-crowd-01.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"approved\": true", "\"approved\": false", StringComparison.Ordinal));
            var snapshot = await new JsonContentCatalog(dir).GetAsync(CancellationToken.None);
            Assert.Null(snapshot.ScenarioById("sc-easy-crowd-01"));
            Assert.NotNull(snapshot.ScenarioById("sc-easy-friend-01"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    internal static string CopyRepoContent()
    {
        var target = Directory.CreateTempSubdirectory("hacek-content-").FullName;
        var source = ContentTestData.RepoContentDirectory;
        foreach (var file in Directory.EnumerateFiles(source, "*.json", SearchOption.AllDirectories))
        {
            var dest = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
        }
        return target;
    }

    private static HashSet<string> ApprovedIn(IEnumerable<string> files, string idKey = "id") =>
        files.Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement)
            .Where(e => e.GetProperty("approved").GetBoolean())
            .Select(e => e.GetProperty(idKey).GetString()!)
            .ToHashSet();

    private static HashSet<string> ApprovedInList(string file, string listKey) =>
        JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty(listKey).EnumerateArray()
            .Where(e => e.GetProperty("approved").GetBoolean())
            .Select(e => e.GetProperty("id").GetString()!)
            .ToHashSet();
}
