using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Contracts;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Admin;

public sealed class AdminValidationTests
{
    private static ContentErrors Check(ScenarioInput input) => ContentValidator.CheckScenario(input, AdminTestData.Brands);

    [Theory]
    [InlineData("Plať přes Vinted hned", "Vinted")]
    [InlineData("VINTED", "Vinted")]
    [InlineData("vinted-platby.cz/pay", "Vinted")]
    [InlineData("ceska   posta ti nese balik", "Česká pošta")]
    [InlineData("Účet u Komercni banky?", "Komerční banka")] // Czech case endings are matched too
    [InlineData("Komerční banka: ověřte účet", "Komerční banka")]
    [InlineData("pošli kód z KB", "KB")]
    [InlineData("csob.cz", "ČSOB")]
    [InlineData("Získej 1000 Robux zdarma", "Robux")]
    [InlineData("free v-bucks", "V-Bucks")]
    [InlineData("Napiš mi na Messenger", "Messenger")]
    [InlineData("seznam.cz/login", "Seznam.cz")]
    [InlineData("Moneta Money Bank vás žádá", "Moneta Money Bank")]
    public void Denylist_matches_whole_words_ignoring_case_and_diacritics(string text, string? expected)
    {
        var hits = RealBrands.Find(text);
        if (expected is null)
            Assert.Empty(hits);
        else
            Assert.Contains(expected, hits);
    }

    [Theory]
    [InlineData("Revoluto ti připsal 100 Kč")]
    [InlineData("Zásilkárna: balík čeká")]
    [InlineData("DPX doručení")]
    [InlineData("Instaglam a Disko Turbo")]
    [InlineData("steamroller kbelík")]
    [InlineData("Seznam věcí na výlet")]
    [InlineData("Tady nemám signál")]
    [InlineData("Stará moneta z dědečkovy sbírky")]
    public void Denylist_ignores_parodies_and_substrings(string text) => Assert.Empty(RealBrands.Find(text));

    [Theory]
    [InlineData(ScenarioKind.TapFlag)]
    [InlineData(ScenarioKind.LiveChat)]
    [InlineData(ScenarioKind.Bet)]
    [InlineData(ScenarioKind.Team)]
    public void Legit_scenario_only_plays_as_blitz_or_var(ScenarioKind kind)
    {
        var legit = AdminTestData.ScenarioInput() with
        {
            IsScam = false, Trigger = null, FlagZoneIds = [], Options = null, CorrectOptionId = null, Breakdown = null,
        };
        Assert.True(Check(legit with { Kinds = [ScenarioKind.Blitz, ScenarioKind.Var] }).IsValid);
        var errors = Check(legit with { Kinds = [kind], Options = AdminTestData.ScenarioInput().Options, CorrectOptionId = AdminTestData.ScenarioInput().CorrectOptionId });
        Assert.Contains("kinds", errors.Errors.Keys);
    }

    [Fact]
    public void Breakdown_trick_must_match_the_trigger()
    {
        var input = AdminTestData.ScenarioInput();
        var errors = Check(input with { Breakdown = input.Breakdown! with { Trick = Trigger.Reward } });
        Assert.Contains("breakdown.trick", errors.Errors.Keys);
    }

    [Fact]
    public void Overlong_text_fields_are_invalid()
    {
        var input = AdminTestData.ScenarioInput();
        var items = input.Scenario.Items.ToList();
        items[0] = items[0] with { Parts = [new Zone("z1", new string('a', ContentValidator.MaxZoneTextLength + 1))] };
        var errors = Check(input with { Scenario = input.Scenario with { Items = items }, FlagZoneIds = [] , Kinds = [ScenarioKind.LiveChat] });
        Assert.Contains("scenario.items[0].parts[0].text", errors.Errors.Keys);

        var article = AdminTestData.ArticleInput();
        var articleErrors = ContentValidator.CheckArticle(article with { Title = new string('a', ContentValidator.MaxTitleLength + 1) }, AdminTestData.Brands);
        Assert.Contains("title", articleErrors.Errors.Keys);
    }

    [Fact]
    public void Fixture_input_is_valid() => Assert.True(Check(AdminTestData.ScenarioInput()).IsValid);

    [Fact]
    public void Every_seed_scenario_and_article_passes()
    {
        var failures = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AdminTestData.RepoRoot, "content", "scenarios"), "*.json"))
        {
            var node = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            node.Remove("approved");
            var errors = Check(node.Deserialize<ScenarioInput>(HacekJson.Options)!);
            if (!errors.IsValid)
                failures.Add($"{Path.GetFileName(file)}: {JsonSerializer.Serialize(errors.Errors)}");
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AdminTestData.RepoRoot, "content", "articles"), "*.json"))
        {
            var node = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            node.Remove("approved");
            node.Remove("updatedAt");
            var errors = ContentValidator.CheckArticle(node.Deserialize<ArticleInput>(HacekJson.Options)!, AdminTestData.Brands);
            if (!errors.IsValid)
                failures.Add($"{Path.GetFileName(file)}: {JsonSerializer.Serialize(errors.Errors)}");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Real_brand_in_text_is_realBrand()
    {
        var input = AdminTestData.ScenarioInput();
        var items = input.Scenario.Items.ToList();
        items[0] = items[0] with { Parts = [new Zone("z1", "hraješ taky na Steam?")] };
        var errors = Check(input with { Scenario = input.Scenario with { Items = items } });
        Assert.Equal(ProblemCodes.RealBrand, errors.Code);
        Assert.Contains("scenario.items[0].parts[0].text", errors.Errors.Keys);
    }

    [Fact]
    public void Unknown_brand_is_realBrand()
    {
        var input = AdminTestData.ScenarioInput();
        var errors = Check(input with { Scenario = input.Scenario with { Brand = "Valve" } });
        Assert.Equal(ProblemCodes.RealBrand, errors.Code);
        Assert.Contains("scenario.brand", errors.Errors.Keys);
    }

    [Fact]
    public void Missing_flag_zone_is_unknownZone()
    {
        var errors = Check(AdminTestData.ScenarioInput() with { FlagZoneIds = ["z3", "nope"] });
        Assert.Equal(ProblemCodes.UnknownZone, errors.Code);
    }

    [Fact]
    public void Id_must_equal_scenario_id()
    {
        var errors = Check(AdminTestData.ScenarioInput() with { Id = "other" });
        Assert.Equal(ProblemCodes.Invalid, errors.Code);
        Assert.Contains("id", errors.Errors.Keys);
    }

    [Fact]
    public void Legit_needs_null_trigger_and_no_flags()
    {
        var errors = Check(AdminTestData.ScenarioInput() with { IsScam = false });
        Assert.Contains("trigger", errors.Errors.Keys);
        Assert.Contains("flagZoneIds", errors.Errors.Keys);
    }

    [Fact]
    public void Live_chat_needs_two_options_and_a_valid_correct_option()
    {
        var input = AdminTestData.ScenarioInput();
        Assert.Contains("options", Check(input with { Options = null, CorrectOptionId = null }).Errors.Keys);
        Assert.Contains("options", Check(input with { Options = [new Option("o1", "a")], CorrectOptionId = "o1" }).Errors.Keys);
        Assert.Contains("correctOptionId", Check(input with { CorrectOptionId = "o9" }).Errors.Keys);
        Assert.Contains("correctOptionId", Check(input with { CorrectOptionId = null }).Errors.Keys);
    }

    [Fact]
    public void Duplicate_zone_ids_are_invalid()
    {
        var input = AdminTestData.ScenarioInput();
        var items = input.Scenario.Items.ToList();
        items[1] = items[1] with { Parts = [new Zone("z1", "duplicate")] };
        Assert.False(Check(input with { Scenario = input.Scenario with { Items = items } }).IsValid);
    }

    [Fact]
    public void Article_flags_must_exist_in_example()
    {
        var errors = ContentValidator.CheckArticle(AdminTestData.ArticleInput() with { FlagZoneIds = ["z99"] }, AdminTestData.Brands);
        Assert.Equal(ProblemCodes.UnknownZone, errors.Code);
    }

    [Fact]
    public void Stat_needs_http_source_and_no_real_brand()
    {
        Assert.True(ContentValidator.CheckStat(AdminTestData.Stat()).IsValid);
        Assert.Contains("sourceUrl", ContentValidator.CheckStat(AdminTestData.Stat() with { SourceUrl = "javascript:alert(1)" }).Errors.Keys);
        Assert.Equal(ProblemCodes.RealBrand, ContentValidator.CheckStat(AdminTestData.Stat() with { Label = "podvody přes Facebook" }).Code);
    }

    [Theory]
    [InlineData("secret", "secret", true)]
    [InlineData("secret", "Secret", false)]
    [InlineData("secre", "secret", false)]
    [InlineData("", "", false)]
    [InlineData("x", "", false)]
    [InlineData(null, "secret", false)]
    public void Token_compare(string? presented, string configured, bool expected) =>
        Assert.Equal(expected, AdminToken.Matches(presented, configured));

    [Fact]
    public void Mapping_round_trips()
    {
        var input = AdminTestData.ScenarioInput();
        var now = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
        var record = AdminMapping.ToRecord(AdminMapping.NewScenario(input, now));
        Assert.False(record.Approved);
        Assert.Equal(now, record.UpdatedAt);
        // Serialized as the base type: only the ScenarioInput members.
        Assert.Equal(
            JsonSerializer.Serialize<ScenarioInput>(input, HacekJson.Options),
            JsonSerializer.Serialize<ScenarioInput>(record, HacekJson.Options));

        var article = AdminTestData.ArticleInput();
        var articleRecord = AdminMapping.ToRecord(AdminMapping.NewArticle(article, now));
        Assert.Equal(JsonSerializer.Serialize(article.Example, HacekJson.Options), JsonSerializer.Serialize(articleRecord.Example, HacekJson.Options));
        Assert.Equal(article.Trick, articleRecord.Trick);
    }
}
