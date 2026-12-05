using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Reveal;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Api.Infrastructure.Json;
using Hacek.Engine;
using static Hacek.Api.Tests.Game.Reveal.RevealTestData;

namespace Hacek.Api.Tests.Game.Reveal;

public sealed class RevealBuilderTests
{
    private static RoomContext Ctx(RoomState state, TestEngine? engine = null) =>
        TestKit.Context(state, engine: engine, content: RevealContent());

    // ───────── Host: counters, shares, teacher ─────────

    [Fact]
    public void Small_class_has_null_shares_and_null_points_returned()
    {
        var state = TestKit.NewState(6);
        Probe(state.Players[0], ProbeKind.SmsCode, Outcome.Fell, 1, pointsLost: 300);
        Probe(state.Players[1], ProbeKind.SupportRestore, Outcome.Resisted, 2);
        state.Probes.Delivered = 2;

        var reveal = RevealBuilder.Build(Ctx(state), new FakeRevealScoring());

        Assert.Equal(2, reveal.Host.MessagesCount);
        Assert.Equal(2, reveal.Host.Counters.Count);
        Assert.All(reveal.Host.Counters, c => Assert.Null(c.Share));
        Assert.Null(reveal.Host.PointsReturned);
        Assert.Equal(200, reveal.Host.BonusPerProbe);
        Assert.All(reveal.Players.Values, p => Assert.True(p.MainTrick?.ClassShare is null));
    }

    [Fact]
    public void Counters_rank_kinds_by_students_who_fell_and_cap_at_four()
    {
        var state = TestKit.NewState(10);
        var p = state.Players;
        for (var i = 0; i < 4; i++) Probe(p[i], ProbeKind.SupportRestore, Outcome.Fell, 1);
        for (var i = 0; i < 2; i++) Probe(p[i], ProbeKind.SmsCode, Outcome.Fell, 2);
        Probe(p[5], ProbeKind.SmsCode, Outcome.Fell, 2);
        Probe(p[5], ProbeKind.SmsCode, Outcome.Fell, 3); // same student twice → counted once
        Probe(p[6], ProbeKind.Boost, Outcome.Resisted, 3); // delivered, nobody fell → share 0
        Probe(p[7], ProbeKind.Lag, Outcome.Fell, 4);
        p[8].PhotoClicked = true;
        p[9].PhotoClicked = true;

        var host = RevealBuilder.ForHost(Ctx(state), 0, new FakeRevealScoring());

        Assert.Equal(
            [
                ("„Obnovilo“ body u falešné podpory", 0.4),
                ("Dalo kód z SMS", 0.3),
                ("Kliklo na „Nahrát vlastní fotku“", 0.2),
                ("Přihlásilo se při „výpadku“", 0.1),
            ],
            host.Counters.Select(c => (c.Label, c.Share!.Value)).ToList());
    }

    [Fact]
    public void Teacher_is_excluded_from_shares_and_shown_in_teacher_caught()
    {
        var state = TestKit.NewState(11, teacher: true); // 10 students + teacher
        var teacher = state.Players[^1];
        Probe(teacher, ProbeKind.SmsCode, Outcome.Fell, 1, pointsLost: 300);
        Probe(teacher, ProbeKind.Gift, Outcome.Fell, 2, pointsLost: 300);
        Probe(state.Players[0], ProbeKind.SmsCode, Outcome.Fell, 1, pointsLost: 300);

        var reveal = RevealBuilder.Build(Ctx(state), new FakeRevealScoring());

        Assert.Equal(new TeacherCaught(teacher.Nick, 2), reveal.Host.TeacherCaught);
        var sms = Assert.Single(reveal.Host.Counters, c => c.Label == "Dalo kód z SMS");
        Assert.Equal(0.1, sms.Share); // 1 of 10 students; the teacher doesn't count
        Assert.DoesNotContain(reveal.Host.Counters, c => c.Label == TriggerLabels.CounterLabel(ProbeKind.Gift));
        Assert.Equal(300, reveal.Host.PointsReturned); // students only
        Assert.DoesNotContain(reveal.Host.Podium, e => e.PlayerId == teacher.PlayerId);
        Assert.True(reveal.Players.ContainsKey(teacher.PlayerId)); // the teacher still gets a deck
    }

    [Fact]
    public void Teacher_who_never_fell_is_not_caught()
    {
        var state = TestKit.NewState(11, teacher: true);
        Probe(state.Players[^1], ProbeKind.Boost, Outcome.Resisted, 1);

        var host = RevealBuilder.ForHost(Ctx(state), 0, new FakeRevealScoring());

        Assert.Null(host.TeacherCaught);
    }

    [Fact]
    public void Stats_are_the_first_two_content_stats()
    {
        var host = RevealBuilder.ForHost(Ctx(TestKit.NewState(3)), 0, new FakeRevealScoring());

        Assert.Equal(["21 137", "2,13 mld. Kč"], host.Stats.Select(s => s.Value).ToList());
        Assert.Equal("https://policie.gov.cz/a", host.Stats[0].SourceUrl);
    }

    // ───────── Returns, podium, heroes, cosmetics ─────────

    [Fact]
    public void Returns_include_bonuses_and_podium_is_ranked_after_returns()
    {
        var state = TestKit.NewState(10);
        var p = state.Players;
        for (var i = 0; i < p.Count; i++) p[i].Score = 1000 + 10 * i;
        // p1 lost 600 to probes and resisted 2 → +1000 returned → top of the podium.
        Probe(p[0], ProbeKind.SmsCode, Outcome.Fell, 1, pointsLost: 300);
        Probe(p[0], ProbeKind.CrowdBonus, Outcome.Fell, 2, pointsLost: 300);
        Probe(p[0], ProbeKind.Boost, Outcome.Resisted, 3);
        Probe(p[0], ProbeKind.Gift, Outcome.Verified, 4, viaAsk: true);
        p[0].Score -= 600;

        var reveal = RevealBuilder.Build(Ctx(state), new FakeRevealScoring());

        var deck = reveal.Players[p[0].PlayerId];
        Assert.Equal(1000, deck.PointsReturned);
        Assert.Equal(1400, deck.FinalScore);
        Assert.Equal(1, deck.FinalRank);
        Assert.Equal(p[0].PlayerId, reveal.Host.Podium[0].PlayerId);
        Assert.Equal(1000, reveal.Host.PointsReturned);
        Assert.Equal(0, p[0].PointsLostToProbes);
    }

    [Fact]
    public void Build_awards_cosmetics_once_and_is_idempotent()
    {
        var state = TestKit.NewState(3);
        var player = state.Players[0];
        Probe(player, ProbeKind.Boost, Outcome.Resisted, 1);
        var scoring = new FakeRevealScoring();
        var ctx = Ctx(state);

        var first = RevealBuilder.Build(ctx, scoring);
        state.Reveal = first;
        var second = RevealBuilder.Build(ctx, scoring);

        Assert.Same(first, second);
        Assert.Equal(3, scoring.ReturnCalls); // once per player, never twice
        Assert.Equal([Badges.DetectiveHat, Badges.CleanSheet], player.Cosmetics);
        Assert.Empty(state.Players[1].Cosmetics); // no probe → no badge
        Assert.Equal(first.Players[player.PlayerId].Badges, player.Cosmetics);
    }

    [Fact]
    public void Heroes_are_students_with_clean_sheet_else_golden_lens_by_rank()
    {
        var state = TestKit.NewState(8, teacher: true);
        var p = state.Players;
        // p1: golden lens but fell once → hero via goldenLens
        Probe(p[0], ProbeKind.Boost, Outcome.Resisted, 1);
        Probe(p[0], ProbeKind.Gift, Outcome.Resisted, 2);
        Probe(p[0], ProbeKind.CrowdBonus, Outcome.Verified, 3);
        Probe(p[0], ProbeKind.SmsCode, Outcome.Fell, 4);
        // p2: clean sheet
        Probe(p[1], ProbeKind.Boost, Outcome.Resisted, 1);
        // p3: fell → not a hero
        Probe(p[2], ProbeKind.Boost, Outcome.Fell, 1);
        // teacher: clean sheet but excluded
        Probe(p[^1], ProbeKind.Boost, Outcome.Resisted, 1);
        p[0].Rank = 2; p[1].Rank = 1; p[2].Rank = 3;

        var host = RevealBuilder.ForHost(Ctx(state), 0, new FakeRevealScoring());

        Assert.Equal(
            [new RevealHero(p[1].Nick, Badges.CleanSheet), new RevealHero(p[0].Nick, Badges.GoldenLens)],
            host.Heroes);
    }

    [Fact]
    public void At_most_five_heroes()
    {
        var state = TestKit.NewState(8);
        foreach (var player in state.Players)
            Probe(player, ProbeKind.Boost, Outcome.Resisted, 1);

        var host = RevealBuilder.ForHost(Ctx(state), 0, new FakeRevealScoring());

        Assert.Equal(RevealBuilder.MaxHeroes, host.Heroes.Count);
        Assert.Equal(state.Players.Take(5).Select(p => p.Nick), host.Heroes.Select(h => h.Nick));
    }

    // ───────── Player deck ─────────

    [Fact]
    public void Main_trick_needs_a_fall_and_two_events_on_the_arm()
    {
        var state = TestKit.NewState(10);
        var withTrick = state.Players[0];
        Probe(withTrick, ProbeKind.Lag, Outcome.Verified, 1);
        Probe(withTrick, ProbeKind.SupportRestore, Outcome.Fell, 2);
        Evidence(withTrick, Trigger.Authority, fells: 2);

        var oneEvent = state.Players[1];
        Probe(oneEvent, ProbeKind.SmsCode, Outcome.Fell, 1);
        Evidence(oneEvent, Trigger.Reward, fells: 1);

        var neverFell = state.Players[2];
        Probe(neverFell, ProbeKind.Boost, Outcome.Resisted, 1);
        Evidence(neverFell, Trigger.Urgency, fells: 0, resists: 3);

        var sameTrick = state.Players[3];
        Quiz(sameTrick, Trigger.Authority, Outcome.Fell);
        Evidence(sameTrick, Trigger.Authority, fells: 2);

        var ctx = Ctx(state);
        var deck = RevealBuilder.ForPlayer(ctx, withTrick, 0);

        Assert.Equal(new MainTrick(Trigger.Authority, "Nejvíc na tebe zabírá autorita", 0.2), deck.MainTrick);
        Assert.Null(RevealBuilder.ForPlayer(ctx, oneEvent, 0).MainTrick);
        Assert.Null(RevealBuilder.ForPlayer(ctx, neverFell, 0).MainTrick);
        Assert.Equal(Trigger.Authority, RevealBuilder.ForPlayer(ctx, sameTrick, 0).MainTrick?.Trigger);
    }

    [Fact]
    public void Closing_line_depends_on_whether_anything_in_the_chain_fell()
    {
        var state = TestKit.NewState(2);
        Probe(state.Players[0], ProbeKind.SmsCode, Outcome.Fell, 1);
        Probe(state.Players[1], ProbeKind.SmsCode, Outcome.Resisted, 1);
        Quiz(state.Players[1], Trigger.Reward, Outcome.Fell); // quiz falls don't change the closing line
        var ctx = Ctx(state);

        Assert.Equal(ChainText.ClosingLine, RevealBuilder.ForPlayer(ctx, state.Players[0], 0).ClosingLine);
        Assert.Equal(ChainText.HeroLine, RevealBuilder.ForPlayer(ctx, state.Players[1], 0).ClosingLine);
    }

    [Fact]
    public void Final_rank_is_among_students_like_the_podium_when_the_teacher_leads()
    {
        var state = TestKit.NewState(3);
        var teacher = state.Players[0];
        teacher.IsTeacher = true;
        teacher.Score = 9000;
        state.Players[1].Score = 5000;
        state.Players[2].Score = 3000;
        var ctx = Ctx(state);
        Scorer.Rerank(ctx);
        Assert.Equal(2, state.Players[1].Rank); // overall: behind the teacher

        var podium = Scorer.Podium(state);
        Assert.Equal(1, podium.Single(e => e.PlayerId == state.Players[1].PlayerId).Rank);
        Assert.Equal(1, RevealBuilder.ForPlayer(ctx, state.Players[1], 0).FinalRank);
        Assert.Equal(2, RevealBuilder.ForPlayer(ctx, state.Players[2], 0).FinalRank);
        Assert.Equal(1, RevealBuilder.ForPlayer(ctx, teacher, 0).FinalRank);
    }

    [Fact]
    public void Deck_carries_lookalike_final_score_rank_and_badges()
    {
        var state = TestKit.NewState(3);
        var player = state.Players[0];
        player.GiftLookalike = new LookalikeRecord { Original = "Mlžný Sumec", Fake = "Mlzný Sumec" };
        Probe(player, ProbeKind.Gift, Outcome.Verified, 1, viaAsk: true);
        player.Score = 5150;
        state.Players[1].Score = 6000;
        player.Rank = 2;

        var deck = RevealBuilder.ForPlayer(Ctx(state), player, 1400);

        Assert.Equal(new RevealLookalike("Mlžný Sumec", "Mlzný Sumec"), deck.Lookalike);
        Assert.Equal(1400, deck.PointsReturned);
        Assert.Equal(5150, deck.FinalScore);
        Assert.Equal(2, deck.FinalRank);
        Assert.Equal([Badges.DetectiveHat, Badges.ShieldPin, Badges.CleanSheet], deck.Badges);
        Assert.Contains("„Mlzný Sumec“", deck.Chain[0].Text);
        Assert.Null(RevealBuilder.ForPlayer(Ctx(state), state.Players[1], 0).Lookalike);
    }

    [Fact]
    public void Same_trick_is_three_scenarios_of_the_trigger_from_three_worlds()
    {
        var state = TestKit.NewState(10);
        var player = state.Players[0];
        player.Worlds = [World.Sms, World.Social];
        player.SeenScenarioIds.Add($"sc-{World.Sms}-{Trigger.Authority}-01");
        Probe(player, ProbeKind.SupportRestore, Outcome.Fell, 1);
        Evidence(player, Trigger.Authority, fells: 2);

        var deck = RevealBuilder.ForPlayer(Ctx(state), player, 0);

        Assert.Equal(3, deck.SameTrick.Count);
        Assert.Equal([World.Sms, World.Social, World.Gaming], deck.SameTrick.Select(s => s.World).ToList());
        Assert.Equal($"Titulek sc-{World.Sms}-{Trigger.Authority}-01", deck.SameTrick[0].Title); // only one in sms
        Assert.Equal($"Titulek sc-{World.Gaming}-{Trigger.Authority}-00", deck.SameTrick[2].Title); // lowest id
        Assert.All(deck.SameTrick, s => Assert.EndsWith("…", s.Preview));
    }

    [Fact]
    public void Same_trick_falls_back_to_last_pick_then_friend()
    {
        var state = TestKit.NewState(2);
        var picked = state.Players[0];
        picked.Arms.LastPicks.Add(Arm.Crowd);
        picked.Arms.LastPicks.Add(Arm.Urgency);
        var content = RevealContent();

        var a = RevealBuilder.SameTrick(content, picked, Trigger.Urgency);
        var deckA = RevealBuilder.ForPlayer(Ctx(state), picked, 0);
        var deckB = RevealBuilder.ForPlayer(Ctx(state), state.Players[1], 0);

        Assert.Equal(a, deckA.SameTrick);
        Assert.All(deckB.SameTrick, s => Assert.Contains($"-{Trigger.Friend}-", s.Title));
        Assert.Equal(3, deckB.SameTrick.Select(s => s.World).Distinct().Count());
    }

    [Fact]
    public void Same_trick_never_uses_legit_scenarios_and_returns_fewer_when_content_is_thin()
    {
        var player = TestKit.NewState(1).Players[0];
        var content = RevealContent(
        [
            Scam("a", Trigger.Reward, World.Gaming),
            Scam("b", Trigger.Reward, World.Gaming),
            Scam("c", null, World.Sms, isScam: false),
        ]);

        var result = RevealBuilder.SameTrick(content, player, Trigger.Reward);

        Assert.Equal(World.Gaming, Assert.Single(result).World);
    }

    [Fact]
    public void Preview_uses_them_text_cut_to_ninety_characters_with_ellipsis()
    {
        var shortFirst = Scam("x", Trigger.Friend, World.Social, true, null,
            "čau máš chvilku? 🙂", "Potřebuju poslat kód, který ti teď přišel, omylem jsem dal tvoje číslo a hrozně spěchám.");

        var preview = RevealBuilder.Preview(shortFirst.Scenario);

        Assert.StartsWith("čau máš chvilku? 🙂 Potřebuju", preview);
        Assert.EndsWith("…", preview);
        Assert.True(preview.Length <= RevealBuilder.PreviewMaxChars + 1);
        Assert.DoesNotContain("Systémová", preview);
        Assert.Equal("Krátké…", RevealBuilder.Preview(Scam("y", Trigger.Friend, World.Social, true, null, "Krátké.").Scenario));
    }

    // ───────── Wire shape ─────────

    [Fact]
    public void Payloads_round_trip_with_hacek_json()
    {
        var state = TestKit.NewState(11, teacher: true);
        foreach (var (player, i) in state.Players.Select((p, i) => (p, i)))
        {
            Probe(player, ProbeKind.SmsCode, i % 2 == 0 ? Outcome.Fell : Outcome.Resisted, 1, pointsLost: 300,
                context: "4 s po postupu na 2. místo");
            Probe(player, ProbeKind.CrowdBonus, Outcome.Timeout, 2);
        }
        state.Probes.Delivered = 22;
        var reveal = RevealBuilder.Build(Ctx(state), new FakeRevealScoring());

        AssertRoundTrip(reveal.Host);
        foreach (var deck in reveal.Players.Values)
            AssertRoundTrip(deck);
        var json = JsonSerializer.Serialize(reveal.Players["p1"], HacekJson.Options);
        Assert.Contains("\"outcome\":\"fell\"", json, StringComparison.Ordinal);
        Assert.Contains("\"probeKind\":\"smsCode\"", json, StringComparison.Ordinal);
        Assert.Contains("\"outcome\":\"ignored\"", json, StringComparison.Ordinal);
    }

    private static void AssertRoundTrip<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, HacekJson.Options);
        var back = JsonSerializer.Deserialize<T>(json, HacekJson.Options);
        Assert.Equal(json, JsonSerializer.Serialize(back, HacekJson.Options));
    }
}
