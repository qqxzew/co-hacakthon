using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Admin;
using Hacek.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Hacek.Api.Tests.Content.ContentTestData;

namespace Hacek.Api.Tests.Content;

/// <summary>Seeder on EF InMemory: inserts missing approved valid items, never overwrites.</summary>
public sealed class ContentSeederTests
{
    private static HacekDbContext NewDb(string name) =>
        new(new DbContextOptionsBuilder<HacekDbContext>()
            .UseInMemoryDatabase(name)
            .ReplaceService<IModelCustomizer, InMemoryModelCustomizer>()
            .Options);

    private static ContentReport Report(ContentSeed seed) => ContentValidation.Validate(seed);

    [Fact]
    public async Task Inserts_every_approved_item_once()
    {
        var name = Guid.NewGuid().ToString("N");
        var seed = RepoSeed;

        await using (var db = NewDb(name))
        {
            var result = await ContentSeeder.SeedAsync(db, seed, Report(seed), Now, CancellationToken.None);
            var report = Report(seed);
            Assert.Equal(seed.Brands.Count(b => report.IsValid(ContentKind.Brand, b.Id)), result.Brands);
            Assert.Equal(seed.Scenarios.Count(s => s.Approved && report.IsValid(ContentKind.Scenario, s.Id)), result.Scenarios);
            Assert.Equal(seed.Articles.Count(a => a.File.Approved && report.IsValid(ContentKind.Article, a.File.Slug)), result.Articles);
            Assert.Equal(seed.Stats.Count(s => s.Approved && report.IsValid(ContentKind.Stat, s.Id)), result.Stats);
        }

        await using (var db = NewDb(name))
        {
            var again = await ContentSeeder.SeedAsync(db, seed, Report(seed), Now, CancellationToken.None);
            Assert.Equal(0, again.Total);
            Assert.All(await db.Scenarios.ToListAsync(), s => Assert.True(s.Approved));
        }
    }

    [Fact]
    public async Task Never_overwrites_an_existing_row()
    {
        var name = Guid.NewGuid().ToString("N");
        var seed = RepoSeed;
        var first = seed.Scenarios.First(s => s.Approved && Report(seed).IsValid(ContentKind.Scenario, s.Id));
        var stat = seed.Stats.First(s => s.Approved);

        await using (var db = NewDb(name))
        {
            var edited = ContentMapping.NewRow(first, Now.AddDays(-1));
            edited.Approved = false;   // the admin unapproved and edited it
            edited.Level = 1;
            db.Scenarios.Add(edited);
            var editedStat = ContentMapping.NewRow(stat, Now.AddDays(-1));
            editedStat.Label = "upraveno adminem";
            db.Stats.Add(editedStat);
            await db.SaveChangesAsync();
        }

        await using (var db = NewDb(name))
            await ContentSeeder.SeedAsync(db, seed, Report(seed), Now, CancellationToken.None);

        await using (var db = NewDb(name))
        {
            var row = await db.Scenarios.SingleAsync(s => s.Id == first.Id);
            Assert.False(row.Approved);
            Assert.Equal(1, row.Level);
            Assert.Equal(Now.AddDays(-1), row.UpdatedAt);
            Assert.Equal("upraveno adminem", (await db.Stats.SingleAsync(s => s.Id == stat.Id)).Label);
            var report = Report(seed);
            Assert.Equal(seed.Scenarios.Count(s => s.Approved && report.IsValid(ContentKind.Scenario, s.Id)), await db.Scenarios.CountAsync());
        }
    }

    [Fact]
    public async Task Skips_unapproved_and_invalid_items()
    {
        var name = Guid.NewGuid().ToString("N");
        var baseFile = RepoSeed.Scenarios.First(s => s.Approved);
        var draft = baseFile with { Id = "draft-1", Scenario = baseFile.Scenario with { ScenarioId = "draft-1" }, Approved = false };
        var broken = baseFile with { Id = "broken-1", Scenario = baseFile.Scenario with { ScenarioId = "broken-1" }, FlagZoneIds = ["nope"] };
        var seed = new ContentSeed
        {
            Directory = RepoSeed.Directory,
            Brands = RepoSeed.Brands,
            Avatars = RepoSeed.Avatars,
            Scenarios = [baseFile, draft, broken],
            Articles = [],
            Stats = [],
            News = [],
            Faq = [],
        };

        await using var db = NewDb(name);
        var result = await ContentSeeder.SeedAsync(db, seed, Report(seed), Now, CancellationToken.None);
        Assert.Equal(1, result.Scenarios);
        Assert.Equal(new[] { baseFile.Id }, await db.Scenarios.Select(s => s.Id).ToListAsync());
    }

    [Fact]
    public async Task Seeded_rows_read_back_through_the_db_catalog()
    {
        var name = Guid.NewGuid().ToString("N");
        var seed = RepoSeed;
        await using (var db = NewDb(name))
            await ContentSeeder.SeedAsync(db, seed, Report(seed), Now, CancellationToken.None);

        var services = new ServiceCollection();
        services.AddDbContext<HacekDbContext>(o => o.UseInMemoryDatabase(name)
            .ReplaceService<IModelCustomizer, InMemoryModelCustomizer>());
        await using var provider = services.BuildServiceProvider();

        var json = new JsonContentCatalog(RepoContentDirectory);
        var fromDb = await new DbContentCatalog(provider.GetRequiredService<IServiceScopeFactory>(), json).GetAsync(CancellationToken.None);
        var fromJson = await json.GetAsync(CancellationToken.None);

        Assert.Equal("db", fromDb.Source);
        Assert.Equal(fromJson.Scenarios.Select(s => s.Id), fromDb.Scenarios.Select(s => s.Id).Order(StringComparer.Ordinal));
        Assert.Equal(fromJson.Stats.Select(s => s.Id), fromDb.Stats.Select(s => s.Id));   // seed order kept
        Assert.Equal(fromJson.Articles.Select(a => a.Slug), fromDb.Articles.Select(a => a.Slug).Order(StringComparer.Ordinal));
        Assert.Equal(fromJson.Brands.Count, fromDb.Brands.Count);

        // Same content after the round trip through the database columns.
        var a = fromJson.ScenarioById("sc-easy-authority-01")!;
        var b = fromDb.ScenarioById("sc-easy-authority-01")!;
        Assert.Equal(Serialize(a), Serialize(b));
        var legit = fromDb.ScenarioById("sc-easy-legit-01")!;
        Assert.Null(legit.Options);
        Assert.Null(legit.Breakdown);
        Assert.Equal(Serialize(fromJson.Articles[0] with { UpdatedAt = Now }), Serialize(fromDb.Articles.First(x => x.Slug == fromJson.Articles[0].Slug)));
    }

    private static string Serialize<T>(T value) =>
        System.Text.Json.JsonSerializer.Serialize(value, Hacek.Api.Infrastructure.Json.HacekJson.Options);
}
