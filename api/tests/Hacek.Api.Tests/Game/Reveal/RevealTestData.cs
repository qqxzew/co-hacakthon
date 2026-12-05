using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Reveal;
using Hacek.Api.Infrastructure.Content;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Reveal;

/// <summary>Builders for reveal/report tests: probe events, quiz events, content with stats and scenarios.</summary>
public static class RevealTestData
{
    private static int _probeIds;

    public static ProbeEvent Probe(PlayerState player, ProbeKind kind, Outcome outcome, int minute,
        Trigger? trigger = null, string? context = null, bool viaAsk = false, int pointsLost = 0)
    {
        var e = new ProbeEvent
        {
            ProbeId = $"pr{Interlocked.Increment(ref _probeIds)}",
            At = TestKit.LessonStart.AddMinutes(minute),
            Kind = kind,
            Trigger = trigger ?? DefaultTrigger(kind),
            Outcome = outcome,
            Context = context,
            ViaAsk = viaAsk,
            PointsLost = pointsLost,
        };
        player.EventLog.Add(e);
        if (outcome == Outcome.Fell)
            player.PointsLostToProbes += pointsLost;
        return e;
    }

    public static void Quiz(PlayerState player, Trigger trigger, Outcome outcome) =>
        player.QuizLog.Add(new QuizEvent { At = TestKit.LessonStart, RoundId = "r1", Trigger = trigger, Outcome = outcome });

    /// <summary>Gives the arm enough evidence to be the MainArm (TestEngine: ≥ 2 events, argmax mean).</summary>
    public static void Evidence(PlayerState player, Trigger trigger, int fells, int resists = 0)
    {
        var engine = new TestEngine();
        for (var i = 0; i < fells; i++)
            engine.Update(player.Arms, (Arm)trigger, Outcome.Fell, 1.0);
        for (var i = 0; i < resists; i++)
            engine.Update(player.Arms, (Arm)trigger, Outcome.Resisted, 1.0);
    }

    public static Trigger? DefaultTrigger(ProbeKind kind) => kind switch
    {
        ProbeKind.PhotoUpload => null,
        ProbeKind.SmsCode => Trigger.Reward,
        ProbeKind.Boost => Trigger.Urgency,
        ProbeKind.Lag or ProbeKind.SupportRestore => Trigger.Authority,
        ProbeKind.AccountRisk => Trigger.LossFear,
        ProbeKind.Gift => Trigger.Friend,
        ProbeKind.CrowdBonus => Trigger.Crowd,
        _ => null,
    };

    public static ContentSnapshot RevealContent(IReadOnlyList<ScenarioDef>? scenarios = null) => new()
    {
        Scenarios = scenarios ?? AllScams(),
        Brands = [],
        Avatars = new AvatarCatalog([new AvatarEntry("default-1", "Základní modrý", true)], [],
            [.. Badges.All.Select(b => new CosmeticEntry(b, b, "test"))]),
        Stats =
        [
            new StatDef("s1", "21 137", "kybernetických trestných činů", "https://policie.gov.cz/a"),
            new StatDef("s2", "2,13 mld. Kč", "ukradli podvodníci", "https://example.cz/b"),
            new StatDef("s3", "40 %", "třetí statistika", "https://example.cz/c"),
        ],
        Articles = [],
        News = [],
        Faq = [],
        Source = "test",
        LoadedAt = TestKit.LessonStart,
    };

    /// <summary>One scam per (trigger, world), plus a second gaming scam per trigger and one legit per world.</summary>
    public static IReadOnlyList<ScenarioDef> AllScams()
    {
        var list = new List<ScenarioDef>();
        foreach (var trigger in Enum.GetValues<Trigger>())
            foreach (var world in Enum.GetValues<World>())
                list.Add(Scam($"sc-{world}-{trigger}-01", trigger, world));
        foreach (var trigger in Enum.GetValues<Trigger>())
            list.Add(Scam($"sc-{World.Gaming}-{trigger}-00", trigger, World.Gaming));
        foreach (var world in Enum.GetValues<World>())
            list.Add(Scam($"sc-{world}-legit-01", null, world, isScam: false));
        return list;
    }

    public static ScenarioDef Scam(string id, Trigger? trigger, World world, bool isScam = true,
        string? firstLine = null, params string[] themTexts)
    {
        var texts = themTexts.Length > 0 ? themTexts : [$"Zpráva {id}: tady je text, který má víc než čtyřicet znaků, aby stačil."];
        var items = new List<ScenarioItem>
        {
            new("i0", ItemFrom.System, [new Zone("z0", "Systémová hláška")]),
        };
        items.AddRange(texts.Select((t, i) => new ScenarioItem($"i{i + 1}", ItemFrom.Them, [new Zone($"z{i + 1}", t)])));
        return new ScenarioDef(
            id, isScam, trigger, world, 2, [ScenarioKind.TapFlag], ["z1"], null, null,
            trigger is { } t2 ? new Breakdown(t2, [firstLine ?? $"Titulek {id}", "Druhý řádek"]) : null,
            new Scenario(id, world, ScenarioChannel.Chat, new ScenarioSender("Odesílatel"), items));
    }
}

/// <summary>Scoring seam fake: the documented Scorer semantics, independent of the rounds-scoring slice.</summary>
public sealed class FakeRevealScoring : IRevealScoring
{
    public int ReturnCalls { get; private set; }

    public int ReturnProbePoints(PlayerState player, GameOptions options)
    {
        ReturnCalls++;
        var returned = player.PointsLostToProbes + options.BonusPerProbe * PlayerFacts.ProbesDefended(player);
        player.Score += returned;
        player.PointsLostToProbes = 0;
        return returned;
    }

    public void Rerank(RoomContext ctx)
    {
        var ordered = ctx.State.Players.OrderByDescending(p => p.Score).ToList(); // stable: join order in ties
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].PrevRank = ordered[i].Rank;
            ordered[i].Rank = i > 0 && ordered[i].Score == ordered[i - 1].Score ? ordered[i - 1].Rank : i + 1;
        }
    }

    public IReadOnlyList<LeaderboardEntry> Podium(RoomState state) =>
    [
        .. state.Students().OrderBy(p => p.Rank).Take(3)
            .Select(p => new LeaderboardEntry(p.PlayerId, p.Nick, p.Avatar, [.. p.Cosmetics], p.Score, p.Rank)),
    ];
}
