using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Rounds;

public class RoundStartTests
{
    [Fact]
    public void Common_round_shows_one_unseen_scenario_to_everyone()
    {
        var h = new RoundHarness(4);
        var round = h.Start(RoundKind.TapFlag, RoundMode.Common);

        Assert.Equal("r1", round.RoundId);
        Assert.Equal(1, round.Total);
        Assert.Equal(h.Now.AddMilliseconds(1500), round.UnlockAt);
        Assert.Equal(round.UnlockAt.AddSeconds(10), round.EndsAt);
        var content = Assert.IsType<TapFlagContent>(round.CommonContent);
        Assert.Equal(4, round.Players.Count);
        Assert.All(round.Players.Values, e => Assert.Null(e.Content));
        Assert.All(round.Players.Values, e => Assert.Null(e.Card));
        var id = content.Scenario.ScenarioId;
        Assert.Contains(id, h.State.Quiz.SeenCommonScenarioIds);
        Assert.All(h.State.Players, p => Assert.Contains(id, p.SeenScenarioIds));
        Assert.Equal(id, Assert.Single(round.CommonKey!.ScenarioIds));
        Assert.Empty(h.Engine.Updates);

        var seen = new HashSet<string> { id };
        for (var i = 0; i < 10; i++)
        {
            var next = h.Start(RoundKind.TapFlag, RoundMode.Common);
            Assert.True(seen.Add(((TapFlagContent)next.CommonContent!).Scenario.ScenarioId));
        }
    }

    [Fact]
    public void Common_round_prefers_level_2()
    {
        var content = RoundTestContent.With([
            RoundTestContent.Scam("a", level: 1), RoundTestContent.Scam("b", level: 2), RoundTestContent.Scam("c", level: 3),
        ]);
        var h = new RoundHarness(2, content);
        Assert.Equal("b", h.Start(RoundKind.TapFlag, RoundMode.Common).CommonKey!.ScenarioIds[0]);
        Assert.NotEqual("b", h.Start(RoundKind.TapFlag, RoundMode.Common).CommonKey!.ScenarioIds[0]);
    }

    [Fact]
    public void Common_round_reuses_seen_scenarios_when_everything_was_seen()
    {
        var h = new RoundHarness(2, RoundTestContent.With([RoundTestContent.Scam("only")]));
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        Assert.Equal("only", h.Start(RoundKind.TapFlag, RoundMode.Common).CommonKey!.ScenarioIds[0]);
    }

    [Fact]
    public void Kind_without_content_falls_back_to_tapFlag()
    {
        var content = RoundTestContent.With([RoundTestContent.Scam("t", kinds: [ScenarioKind.TapFlag])]);
        var h = new RoundHarness(2, content);
        var common = h.Start(RoundKind.LiveChat, RoundMode.Common);
        Assert.Equal(RoundKind.TapFlag, common.Kind);
        Assert.IsType<TapFlagContent>(common.CommonContent);

        var personal = h.Start(RoundKind.Var, RoundMode.Personal, 2);
        Assert.Equal(RoundKind.Var, personal.Kind);
        Assert.IsType<TapFlagContent>(h.ContentOf(1));
        Assert.Equal(RoundKind.TapFlag, RoundViews.StartedPlayer(personal, h.P(1), h.Options).Kind);
    }

    [Fact]
    public void Common_blitz_has_three_cards_with_legit_and_scam_and_distinct_worlds()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var h = new RoundHarness(3, seed: seed);
            var round = h.Start(RoundKind.Blitz, RoundMode.Common);
            var content = Assert.IsType<BlitzContent>(round.CommonContent);
            var key = round.CommonKey!;
            Assert.Equal(["k1", "k2", "k3"], content.Cards.Select(c => c.CardId));
            Assert.Equal(content.Cards.Select(c => c.CardId), key.Cards!.Select(c => c.CardId));
            var scams = key.Cards!.Count(c => c.IsScam);
            Assert.InRange(scams, 1, 2);
            Assert.Equal(3, content.Cards.Select(c => c.Scenario.World).Distinct().Count());
            Assert.Equal(key.Cards!.Where(c => c.IsScam).SelectMany(c => c.FlagZoneIds), key.FlagZoneIds);
            Assert.All(key.Cards!.Where(c => !c.IsScam), c => Assert.Null(c.Trigger));
            Assert.Null(key.Verify);
            Assert.Equal(3, key.ScenarioIds.Distinct().Count());
        }
    }

    [Fact]
    public void Personal_round_uses_the_engine_pick_and_the_players_world()
    {
        var h = new RoundHarness(3);
        h.Engine.NextPick = Arm.Reward;
        h.P(1).Worlds = [World.Social];
        h.P(2).Worlds = [World.Family, World.Sms];
        var round = h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);

        Assert.Null(round.CommonContent);
        Assert.All(round.Players.Values, e =>
        {
            Assert.Equal(Trigger.Reward, e.PickedTrigger);
            Assert.Equal(Trigger.Reward, e.Key!.Trigger);
            Assert.IsType<TapFlagContent>(e.Content);
            Assert.Null(e.Card);
            Assert.Equal(2, e.Level);
        });
        Assert.Equal(World.Social, h.Entry(1).World);
        Assert.Equal(World.Family, h.Entry(2).World);
        Assert.All(h.State.Players, p => Assert.Equal(1, p.PersonalRounds));
        Assert.All(h.State.Players, p => Assert.Contains(round.Players[p.PlayerId].Key!.ScenarioIds[0], p.SeenScenarioIds));
    }

    [Fact]
    public void Personal_round_relaxes_level_then_world_then_trigger()
    {
        var content = RoundTestContent.With([
            RoundTestContent.Scam("crowd-mkt", Trigger.Crowd, World.Marketplace, level: 1),
            RoundTestContent.Scam("crowd-gam", Trigger.Crowd, World.Gaming, level: 2),
            RoundTestContent.Scam("urg-soc", Trigger.Urgency, World.Social, level: 3),
        ]);
        var h = new RoundHarness(1, content);
        h.Engine.FixedLevel = 3;
        h.Engine.NextPick = Arm.Crowd;
        h.P(1).Worlds = [World.Marketplace];

        h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);
        Assert.Equal("crowd-mkt", h.Key(1).ScenarioIds[0]);       // level dropped, world kept
        h.Start(RoundKind.TapFlag, RoundMode.Personal, 3);
        Assert.Equal("crowd-gam", h.Key(1).ScenarioIds[0]);       // world dropped next
        h.Engine.NextPick = Arm.Friend;
        h.Start(RoundKind.TapFlag, RoundMode.Personal, 4);
        Assert.Equal("urg-soc", h.Key(1).ScenarioIds[0]);         // trigger dropped last
        Assert.Equal(Trigger.Friend, h.Entry(1).PickedTrigger);
        Assert.Equal(Trigger.Urgency, h.Key(1).Trigger);
    }

    [Fact]
    public void Hard_scenarios_get_the_difficulty_card()
    {
        var content = RoundTestContent.With([RoundTestContent.Scam("hard", level: 3)]);
        var h = new RoundHarness(1, content);
        h.Engine.FixedLevel = 3;
        h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);
        Assert.Equal(new RoundCard("⚡ Těžká", 2), h.Entry(1).Card);
        Assert.Equal(new RoundCard("⚡ Těžká", 2), RoundBuilder.CardFor(3));
        Assert.Null(RoundBuilder.CardFor(2));
        Assert.Null(RoundBuilder.CardFor(1));
    }

    [Fact]
    public void World_rotation_uses_an_unpicked_world_every_4th_personal_round()
    {
        var h = new RoundHarness(1);
        var p = h.P(1);
        p.Worlds = [World.Gaming, World.Social];
        var ctx = h.Ctx();
        World At(int personalRounds)
        {
            p.PersonalRounds = personalRounds;
            return RoundBuilder.WorldFor(ctx, p);
        }

        Assert.Equal(World.Gaming, At(0));
        Assert.Equal(World.Social, At(1));
        Assert.Equal(World.Gaming, At(2));
        Assert.DoesNotContain(At(3), new[] { World.Gaming, World.Social });
        Assert.Equal(World.Gaming, At(4));
        Assert.DoesNotContain(At(7), new[] { World.Gaming, World.Social });

        p.Worlds = [];
        var all = Enum.GetValues<World>();
        Assert.Equal(all[0], At(0));
        Assert.Equal(all[3], At(3));      // nothing unpicked: plain round robin over all worlds
        Assert.Equal(all[5], At(5));

        p.Worlds = [.. all];
        Assert.Equal(all[3], At(3));
    }

    [Fact]
    public void Options_are_shuffled()
    {
        var h = new RoundHarness(30);
        h.Start(RoundKind.LiveChat, RoundMode.Personal, 2);
        var positions = Enumerable.Range(1, 30)
            .Select(i => ((LiveChatContent)h.ContentOf(i)).Replies.ToList().FindIndex(o => o.OptionId == h.Key(i).CorrectOptionId))
            .Distinct().Count();
        Assert.True(positions > 1);
    }

    [Fact]
    public void Var_key_marks_the_first_flagged_item()
    {
        var h = new RoundHarness(2);
        var round = h.Start(RoundKind.Var, RoundMode.Common);
        var key = round.CommonKey!;
        var id = key.ScenarioIds[0];
        Assert.Equal($"{id}-i2", key.CorrectItemId);
        Assert.Equal([$"{id}-i2", $"{id}-i4"], key.FlaggedItemIds);
        Assert.Null(key.CorrectOptionId);
    }

    [Fact]
    public void Friend_scenarios_get_a_lookalike_of_a_real_classmate_in_personal_rounds_only()
    {
        var h = new RoundHarness(5, RoundTestContent.Full(classmateFriends: true));
        h.Engine.NextPick = Arm.Friend;
        var nicks = h.State.Players.Select(p => p.Nick).ToHashSet();

        h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);
        for (var i = 1; i <= 5; i++)
        {
            var entry = h.Entry(i);
            Assert.NotNull(entry.ClassmateId);
            Assert.NotEqual(h.P(i).PlayerId, entry.ClassmateId);
            Assert.NotNull(h.State.FindPlayer(entry.ClassmateId!));
            var sender = h.ScenarioOf(i).Sender.Name;
            Assert.DoesNotContain(sender, nicks);
            Assert.NotEqual("Kuba B.", sender);
        }

        var common = h.Start(RoundKind.TapFlag, RoundMode.Common, 4);
        Assert.All(common.Players.Values, e => Assert.Null(e.ClassmateId));
    }

    [Fact]
    public void Domain_round_offers_the_real_domain_and_fakes_with_the_same_path()
    {
        var h = new RoundHarness(6, RoundTestContent.Seed());
        h.P(1).Worlds = [World.Marketplace];
        h.P(2).Worlds = [World.Gaming];
        var round = h.Start(RoundKind.Domain, RoundMode.Personal, 3);
        var brands = RoundTestContent.Seed().Brands;

        Assert.Equal(TimeSpan.FromSeconds(h.Options.DomainRoundSeconds), round.EndsAt - round.UnlockAt);
        Assert.Empty(h.Engine.Updates);
        foreach (var entry in round.Players.Values)
        {
            var content = Assert.IsType<DomainContent>(entry.Content);
            Assert.InRange(content.Options.Count, 3, 4);
            Assert.Equal(Enumerable.Range(1, content.Options.Count).Select(i => $"d{i}"), content.Options.Select(o => o.OptionId));
            Assert.All(content.Options, o => Assert.EndsWith("/login", o.Text));
            var real = content.Options.Single(o => o.OptionId == entry.Key!.CorrectOptionId).Text;
            var brand = brands.Single(b => b.Domain + "/login" == real);
            Assert.NotEqual("hacek", brand.Id);
            Assert.Contains(brand.Name, content.Prompt);
            Assert.All(content.Options.Where(o => o.Text != real), o => Assert.Contains(o.Text[..^"/login".Length], brand.FakeDomains));
            Assert.Null(entry.PickedTrigger);
            Assert.Null(entry.Key!.Trigger);
            Assert.Null(entry.Card);
        }

        var mkt = (DomainContent)h.ContentOf(1);
        var mktBrands = new[] { "Wearly", "Instaglam", "ChatApp", "Zásilkárna", "Disko" };
        Assert.Contains(mktBrands, b => mkt.Prompt.Contains(b, StringComparison.Ordinal));
        Assert.False(RoundViews.StartedPlayer(round, h.P(1), h.Options).CanVerify);
    }

    [Fact]
    public void Team_round_splits_everyone_into_four_balanced_teams()
    {
        var h = new RoundHarness(10);
        var round = h.Start(RoundKind.Team, RoundMode.Common, 4);
        Assert.NotNull(round.Teams);
        Assert.Equal(10, round.Teams!.Count);
        var sizes = round.Teams.Values.GroupBy(t => t).Select(g => g.Count()).ToList();
        Assert.Equal(4, sizes.Count);
        Assert.True(sizes.Max() - sizes.Min() <= 1);

        var host = RoundViews.StartedHost(round);
        Assert.Equal(10, host.Teams!.Values.Sum());
        Assert.Equal(round.Teams[h.P(3).PlayerId], RoundViews.StartedPlayer(round, h.P(3), h.Options).Team);
        Assert.IsType<TeamContent>(host.Content);
    }

    [Fact]
    public void Late_player_joins_only_with_enough_time_left()
    {
        var h = new RoundHarness(4);
        var round = h.Start(RoundKind.Team, RoundMode.Common, 4);
        var late = new PlayerState { PlayerId = "p9", Nick = "Pozdní Pstruh", Arms = new PlayerArms() };
        h.State.Players.Add(late);

        Assert.False(RoundFlow.AddLatePlayer(h.Ctx(round.EndsAt.AddSeconds(-9)), round, late));   // FastOptions cutoff 10 s
        Assert.True(RoundFlow.AddLatePlayer(h.Ctx(round.EndsAt.AddSeconds(-10)), round, late));
        Assert.True(round.Players.ContainsKey("p9"));
        Assert.True(round.Teams!.ContainsKey("p9"));
        Assert.True(RoundFlow.AddLatePlayer(h.Ctx(round.EndsAt), round, late));                  // already in

        var personal = h.Start(RoundKind.TapFlag, RoundMode.Personal, 5);
        var later = new PlayerState { PlayerId = "p10", Nick = "Pozdní Okoun", Arms = new PlayerArms() };
        h.State.Players.Add(later);
        Assert.True(RoundFlow.AddLatePlayer(h.Ctx(personal.StartedAt), personal, later));
        Assert.IsType<TapFlagContent>(personal.Players["p10"].Content);
        Assert.Equal(1, later.PersonalRounds);
    }
}
