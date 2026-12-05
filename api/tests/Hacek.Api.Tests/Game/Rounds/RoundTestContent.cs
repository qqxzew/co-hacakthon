using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Contract;

namespace Hacek.Api.Tests.Game.Rounds;

/// <summary>Content for rounds/scoring tests: small hand-made snapshots with predictable ids, and the repo seed
/// (content/*.json, approved only) loaded directly so these tests don't depend on the content slice.</summary>
public static class RoundTestContent
{
    private static readonly Lazy<ContentSnapshot> SeedSnapshot = new(LoadSeed);

    public static ContentSnapshot Seed() => SeedSnapshot.Value;

    public static ContentSnapshot With(IEnumerable<ScenarioDef> scenarios, IEnumerable<BrandDef>? brands = null) => new()
    {
        Scenarios = [.. scenarios],
        Brands = [.. brands ?? DefaultBrands],
        Avatars = TestKit.EmptyContent().Avatars,
        Stats = [],
        Articles = [],
        News = [],
        Faq = [],
        Source = "test",
        LoadedAt = TestKit.LessonStart,
    };

    public static readonly BrandDef[] DefaultBrands =
    [
        new("vapor", "Vapor", "game store", "vapor.com", ["vapor-login.net", "vap0r-trade.com", "vapor-gift.cz"]),
        new("wearly", "Wearly", "clothes", "wearly.cz", ["wearly-platby.cz", "wearly-pay.com"]),
        new("hacek", "Háček", "the game", "hacek.app", ["hacek-support.net", "hacek-body.cz"]),
    ];

    public static readonly ScenarioKind[] AllScamKinds =
        [ScenarioKind.TapFlag, ScenarioKind.LiveChat, ScenarioKind.Var, ScenarioKind.Bet, ScenarioKind.Team, ScenarioKind.Blitz];

    /// <summary>
    /// A scam with items i1 (them: z1 innocent), i2 (them: z2 FLAG, z3), i3 (me: z4), i4 (them: z5 FLAG); options
    /// o1, o2 (correct), o3. Ids are prefixed with the scenario id ("{id}-z2").
    /// </summary>
    public static ScenarioDef Scam(string id, Trigger trigger = Trigger.Urgency, World world = World.Gaming, int level = 2,
        ScenarioKind[]? kinds = null, bool looksLikeClassmate = false, string? brand = "Vapor",
        ScenarioChannel channel = ScenarioChannel.Chat)
    {
        var scenario = new Scenario(id, world, channel,
            new ScenarioSender("Kuba B.", "+420 7XX XXX 532", false, looksLikeClassmate ? true : null),
            [
                Item(id, "i1", ItemFrom.Them, "z1"),
                Item(id, "i2", ItemFrom.Them, "z2", "z3"),
                Item(id, "i3", ItemFrom.Me, "z4"),
                Item(id, "i4", ItemFrom.Them, "z5"),
            ],
            brand);
        return new ScenarioDef(id, true, trigger, world, level, kinds ?? AllScamKinds, [$"{id}-z2", $"{id}-z5"],
            [new($"{id}-o1", "jasně"), new($"{id}-o2", "ověřím si to"), new($"{id}-o3", "pošli znova")],
            $"{id}-o2", new Breakdown(trigger, ["Cizí odkaz.", "Tlak na čas.", "Ověř si to jinou cestou."]), scenario);
    }

    public static ScenarioDef Legit(string id, World world = World.Gaming, string? brand = "Vapor") =>
        new(id, false, null, world, 2, [ScenarioKind.Blitz], [], null, null, null,
            new Scenario(id, world, ScenarioChannel.Email, new ScenarioSender("Vapor", "noreply@vapor.com", true),
                [Item(id, "i1", ItemFrom.Them, "z1")], brand));

    /// <summary>One scam of every trigger in every world (all kinds, level 2) plus 2 legit blitz cards per world.</summary>
    public static ContentSnapshot Full(bool classmateFriends = false)
    {
        var list = new List<ScenarioDef>();
        foreach (var world in Enum.GetValues<World>())
        {
            foreach (var trigger in Enum.GetValues<Trigger>())
                list.Add(Scam($"s-{world}-{trigger}", trigger, world,
                    looksLikeClassmate: classmateFriends && trigger == Trigger.Friend));
            list.Add(Legit($"l-{world}-1", world));
            list.Add(Legit($"l-{world}-2", world));
        }

        return With(list);
    }

    private static ScenarioItem Item(string id, string itemId, ItemFrom from, params string[] zones) =>
        new($"{id}-{itemId}", from, [.. zones.Select(z => new Zone($"{id}-{z}", $"text {z}"))]);

    private static readonly JsonSerializerOptions Lenient = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static ContentSnapshot LoadSeed()
    {
        var dir = Path.Combine(Path.GetDirectoryName(Fixtures.Dir)!, "..", "content");
        var scenarios = new List<ScenarioDef>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(dir, "scenarios"), "*.json").Order(StringComparer.Ordinal))
        {
            var node = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            if (node["approved"]?.GetValue<bool>() != true)
                continue;
            node.Remove("approved");
            scenarios.Add(node.Deserialize<ScenarioDef>(Lenient)!);
        }

        var brands = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "brands.json")))!["brands"]!.Deserialize<List<BrandDef>>(Lenient)!;
        return With(scenarios, brands);
    }
}
