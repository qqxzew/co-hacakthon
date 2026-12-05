using Hacek.Api.Infrastructure.Content;
using static Hacek.Api.Tests.Content.ContentTestData;

namespace Hacek.Api.Tests.Content;

/// <summary>Seed validation reuses the admin rules: broken items are reported and never served or seeded.</summary>
public sealed class ContentValidationTests
{
    private static ScenarioFile Pick(string id) => RepoSeed.Scenarios.Single(s => s.Id == id);

    private static ContentSeed With(params ScenarioFile[] scenarios) => new()
    {
        Directory = RepoSeed.Directory,
        Brands = RepoSeed.Brands,
        Avatars = RepoSeed.Avatars,
        Scenarios = [.. RepoSeed.Scenarios, .. scenarios],
        Articles = RepoSeed.Articles,
        Stats = RepoSeed.Stats,
        News = RepoSeed.News,
        Faq = RepoSeed.Faq,
    };

    private static ScenarioFile Variant(string newId, Func<ScenarioFile, ScenarioFile> change)
    {
        var baseFile = Pick("sc-easy-authority-01");
        var renamed = baseFile with { Id = newId, Scenario = baseFile.Scenario with { ScenarioId = newId } };
        return change(renamed);
    }

    [Fact]
    public void Unknown_flag_zone_is_rejected()
    {
        var bad = Variant("bad-zone", s => s with { FlagZoneIds = ["no-such-zone"] });
        var report = ContentValidation.Validate(With(bad));
        Assert.Contains(report.Issues, i => i.Kind == ContentKind.Scenario && i.Id == "bad-zone" && i.Field == "flagZoneIds");
        Assert.False(report.IsValid(ContentKind.Scenario, "bad-zone"));
        Assert.True(report.IsValid(ContentKind.Scenario, "sc-easy-authority-01"));
    }

    [Fact]
    public void Brand_outside_brands_json_is_rejected()
    {
        var bad = Variant("bad-brand", s => s with { Scenario = s.Scenario with { Brand = "Neznámá značka" } });
        var report = ContentValidation.Validate(With(bad));
        Assert.Contains(report.Issues, i => i.Id == "bad-brand" && i.Field == "scenario.brand");
    }

    [Fact]
    public void Real_brand_name_in_text_is_rejected()
    {
        var bad = Variant("bad-real", s => s with
        {
            Scenario = s.Scenario with
            {
                Items = [new ScenarioItem("i1", ItemFrom.Them, [new Zone("easy-sup-z3", "Napiš mi na WhatsApp"),
                    new Zone("easy-sup-z5", "x"), new Zone("easy-sup-z6", "y"), new Zone("easy-sup-z7", "z")])],
            },
        });
        var report = ContentValidation.Validate(With(bad));
        Assert.Contains(report.Issues, i => i.Id == "bad-real" && i.Message.Contains("WhatsApp", StringComparison.Ordinal));
    }

    [Fact]
    public void Real_brand_in_brands_json_is_rejected()
    {
        var seed = new ContentSeed
        {
            Directory = RepoSeed.Directory,
            Brands = [.. RepoSeed.Brands, new BrandDef("steam", "Steam", "game store", "steam.com", ["steam-gift.com"])],
            Avatars = RepoSeed.Avatars,
            Scenarios = [],
            Articles = [],
            Stats = [],
            News = [],
            Faq = [],
        };
        var report = ContentValidation.Validate(seed);
        Assert.False(report.IsValid(ContentKind.Brand, "steam"));
        Assert.True(report.IsValid(ContentKind.Brand, "vapor"));
    }

    [Fact]
    public void Duplicate_ids_make_every_copy_unusable()
    {
        var report = ContentValidation.Validate(With(Pick("sc-gam-crowd-01")));
        Assert.False(report.IsValid(ContentKind.Scenario, "sc-gam-crowd-01"));
    }

    [Fact]
    public void Invalid_and_unapproved_items_are_left_out_of_the_snapshot()
    {
        var bad = Variant("bad-zone", s => s with { FlagZoneIds = ["no-such-zone"] });
        var draft = Variant("draft-1", s => s with { Approved = false });
        var seed = With(bad, draft);
        var snapshot = JsonContentCatalog.BuildSnapshot(seed, ContentValidation.Validate(seed), Now);
        Assert.Null(snapshot.ScenarioById("bad-zone"));
        Assert.Null(snapshot.ScenarioById("draft-1"));
        Assert.NotNull(snapshot.ScenarioById("sc-easy-authority-01"));
    }
}
