using Hacek.Api.Infrastructure.Content;
using static Hacek.Api.Tests.Content.ContentTestData;

namespace Hacek.Api.Tests.Content;

public sealed class ContentSnapshotTests
{
    private static readonly ContentSnapshot Content = Snapshot(
        scenarios:
        [
            Scenario("c", World.Gaming, Trigger.Reward, level: 3),
            Scenario("a", World.Gaming, Trigger.Urgency, level: 2, kinds: [ScenarioKind.TapFlag, ScenarioKind.Var]),
            Scenario("b", World.Sms, Trigger.Urgency, level: 2),
            Scenario("d", World.Sms, trigger: null, level: 1, isScam: false, kinds: [ScenarioKind.Blitz]),
        ],
        brands:
        [
            new BrandDef("wearly", "Wearly", "second-hand clothes app", "wearly.cz", ["wearly-pay.com"]),
            new BrandDef("kpb", "KPB banka", "bank", "kpb.cz", ["kpb-overeni.cz"]),
        ]);

    private static string[] Ids(IReadOnlyList<ScenarioDef> found) => [.. found.Select(s => s.Id)];

    [Fact]
    public void Find_filters_by_kind_in_id_order()
    {
        Assert.Equal(["a", "b", "c"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag))));
        Assert.Equal(["a"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.Var))));
        Assert.Equal(["d"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.Blitz))));
        Assert.Empty(Content.Find(new ScenarioQuery(ScenarioKind.Team)));
    }

    [Fact]
    public void Find_applies_every_non_null_field()
    {
        Assert.Equal(["a", "c"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, World: World.Gaming))));
        Assert.Equal(["a", "b"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, Trigger: Trigger.Urgency))));
        Assert.Equal(["c"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, Level: 3))));
        Assert.Equal(["b"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, World.Sms, Trigger.Urgency, 2, true))));
        Assert.Empty(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, IsScam: false)));
        Assert.Equal(["d"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.Blitz, IsScam: false))));
        Assert.Equal(["c"], Ids(Content.Find(new ScenarioQuery(ScenarioKind.TapFlag, ExcludeIds: new HashSet<string> { "a", "b" }))));
    }

    [Fact]
    public void Lookups_by_id_and_brand_name()
    {
        Assert.Equal("b", Content.ScenarioById("b")?.Id);
        Assert.Null(Content.ScenarioById("B"));
        Assert.Null(Content.ScenarioById("zzz"));
        Assert.Equal("wearly", Content.BrandByName("Wearly")?.Id);
        Assert.Equal("kpb", Content.BrandByName("kpb BANKA")?.Id);
        Assert.Null(Content.BrandByName("Vinted"));
    }

    [Fact]
    public void Avatar_catalog_helpers()
    {
        var avatars = ContentMapping.ToAvatars(RepoSeed.Avatars);
        Assert.True(avatars.IsSkin("default-1"));
        Assert.False(avatars.IsAnimal("default-1"));
        Assert.All(avatars.DefaultSkins, s => Assert.True(s.IsDefault));
        Assert.NotEmpty(avatars.DefaultSkins);
    }
}
