using System.Runtime.CompilerServices;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Faq;
using Hacek.Api.Features.News;
using Hacek.Api.Infrastructure.Content;

namespace Hacek.Api.Tests.Content;

internal static class ContentTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The repo content/ folder: the production upward search from the test bin directory, or (test
    /// binaries built outside the repo) relative to this source file.</summary>
    public static string RepoContentDirectory { get; } = FindContent();

    private static string FindContent([CallerFilePath] string sourceFile = "")
    {
        try
        {
            return JsonContentCatalog.ResolveDirectory(new ContentOptions());
        }
        catch (DirectoryNotFoundException)
        {
            // tests/Hacek.Api.Tests/Content/ → repo root/content
            var fromSource = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", "..", "..", "content"));
            return JsonContentCatalog.ResolveDirectory(new ContentOptions { Directory = fromSource });
        }
    }

    private static readonly Lazy<ContentSeed> RepoSeedLazy = new(() => ContentSeed.Load(RepoContentDirectory));

    public static ContentSeed RepoSeed => RepoSeedLazy.Value;

    public static ScenarioDef Scenario(string id, World world = World.Gaming, Trigger? trigger = Trigger.Urgency,
        int level = 2, bool isScam = true, params ScenarioKind[] kinds) =>
        new(id, isScam, isScam ? trigger : null, world, level, kinds.Length == 0 ? [ScenarioKind.TapFlag] : kinds,
            isScam ? ["z1"] : [], null, null, null,
            new Scenario(id, world, ScenarioChannel.Chat, new ScenarioSender("Někdo"),
                [new ScenarioItem("i1", ItemFrom.Them, [new Zone("z1", "Ahoj")])]));

    public static Article Article(string slug, World world = World.Sms, Trigger trick = Trigger.LossFear) => new()
    {
        Slug = slug,
        World = world,
        Title = "Titulek " + slug,
        Lead = "Perex",
        Trick = trick,
        Example = new Scenario("ex-" + slug, world, ScenarioChannel.Sms, new ScenarioSender("KPB banka"),
            [new ScenarioItem("i1", ItemFrom.Them, [new Zone("z1", "Text")])], "KPB banka"),
        FlagZoneIds = ["z1"],
        WhyItWorks = ["Protože."],
        WhatToDo = ["Zavolej 158."],
        RealCase = null,
        UpdatedAt = Now,
    };

    public static NewsItem News(string id, DateOnly publishedAt) => new()
    {
        Id = id,
        PublishedAt = publishedAt,
        Title = "Zpráva " + id,
        Summary = "Shrnutí.",
        World = null,
        Trick = null,
        SourceUrl = "https://policie.gov.cz/" + id,
        SourceName = "Policie ČR",
    };

    public static FaqItem Faq(string id, FaqAudience audience, int order) => new()
    {
        Id = id,
        Audience = audience,
        Question = "Otázka " + id,
        Answer = "Odpověď.",
        Order = order,
    };

    public static ContentSnapshot Snapshot(
        IReadOnlyList<ScenarioDef>? scenarios = null,
        IReadOnlyList<Article>? articles = null,
        IReadOnlyList<StatDef>? stats = null,
        IReadOnlyList<NewsItem>? news = null,
        IReadOnlyList<FaqItem>? faq = null,
        IReadOnlyList<BrandDef>? brands = null,
        string source = "test") => new()
    {
        Scenarios = scenarios ?? [],
        Brands = brands ?? [],
        Avatars = new AvatarCatalog([new AvatarEntry("default-1", "Základní modrý", true)], [], []),
        Stats = stats ?? [],
        Articles = articles ?? [],
        News = news ?? [],
        Faq = faq ?? [],
        Source = source,
        LoadedAt = Now,
    };
}

/// <summary>An IContentCatalog returning a fixed snapshot (or failing), counting calls.</summary>
internal sealed class FakeCatalog(Func<CancellationToken, Task<ContentSnapshot>> load) : IContentCatalog
{
    private int _calls;
    private int _invalidations;

    public FakeCatalog(ContentSnapshot snapshot) : this(_ => Task.FromResult(snapshot)) { }

    public int Calls => _calls;
    public int Invalidations => _invalidations;

    public async ValueTask<ContentSnapshot> GetAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        return await load(ct);
    }

    public void Invalidate() => Interlocked.Increment(ref _invalidations);
}
