using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;

namespace Hacek.Api.Tests.Game.Rounds;

public class ChestsTests
{
    private static readonly RoundState Round = new() { RoundId = "r1" };

    private static HubErrorCode Code(Action act) => Assert.Throws<GameException>(act).Code;

    [Fact]
    public void Armed_chest_waits_for_a_correct_answer()
    {
        // Every chest needs a correct answer: a chest after a wrong one would tell the kid it is special.
        var h = new RoundHarness(2);
        h.P(1).ChestProbeWanted = true;
        Assert.Null(Chests.MaybeOffer(h.Ctx(), Round, h.P(1), correct: false));
        Assert.True(h.P(1).ChestProbeWanted);
        Assert.Empty(h.State.Chests);

        Assert.NotNull(Chests.MaybeOffer(h.Ctx(), Round, h.P(1), correct: true));
        Assert.False(h.P(1).ChestProbeWanted);
        Assert.True(Assert.Single(h.State.Chests).ProbeArmed);
    }

    [Fact]
    public void Armed_chest_at_the_probe_limit_falls_back_to_a_normal_item()
    {
        var h = new RoundHarness(2);
        h.P(1).ChestProbeWanted = true;
        var offer = Chests.MaybeOffer(h.Ctx(), Round, h.P(1), correct: true);
        h.P(1).ProbeCount = h.Options.MaxProbesPerPlayer; // e.g. the photo tile was clicked meanwhile

        Assert.IsNotType<ChestProbe>(Chests.Open(h.Ctx(), h.P(1), offer!.ChestId, 0));
        Assert.Empty(h.State.Chests);
    }

    [Fact]
    public void Armed_chest_is_offered_after_a_correct_answer_and_yields_the_probe_item()
    {
        var h = new RoundHarness(2);
        h.P(1).ChestProbeWanted = true;
        var offer = Chests.MaybeOffer(h.Ctx(), Round, h.P(1), correct: true);

        Assert.NotNull(offer);
        Assert.False(h.P(1).ChestProbeWanted);
        var chest = Assert.Single(h.State.Chests);
        Assert.True(chest.ProbeArmed);
        Assert.Equal(offer!.ChestId, chest.ChestId);
        Assert.Equal("p1", chest.PlayerId);
        Assert.Equal("r1", chest.RoundId);
        Assert.Equal(h.Now.AddMilliseconds(h.Options.GapMs), chest.ExpiresAt);

        Assert.IsType<ChestProbe>(Chests.Open(h.Ctx(), h.P(1), offer.ChestId, 2));
        Assert.Empty(h.State.Chests);
        Assert.Empty(h.Out.Log);       // nothing hints at a probe
    }

    [Fact]
    public void Wrong_answers_get_no_chest()
    {
        var h = new RoundHarness(2);
        for (var i = 0; i < 50; i++)
            Assert.Null(Chests.MaybeOffer(h.Ctx(), Round, h.P(1), correct: false));
    }

    [Fact]
    public void Correct_answers_get_a_chest_about_35_percent_of_the_time()
    {
        var h = new RoundHarness(2);
        var offered = 0;
        for (var i = 0; i < 4000; i++)
            offered += Chests.MaybeOffer(h.Ctx(), Round, h.P(1), true) is null ? 0 : 1;
        Assert.InRange(offered / 4000.0, 0.31, 0.39);
    }

    [Fact]
    public void Bottom_30_percent_gets_the_comeback_chance()
    {
        var h = new RoundHarness(10);
        for (var i = 0; i < 10; i++)
            h.State.Players[i].Score = 1000 * i;
        Assert.True(Chests.IsBottom(h.State, h.P(1)));
        Assert.True(Chests.IsBottom(h.State, h.P(3)));
        Assert.False(Chests.IsBottom(h.State, h.P(4)));

        var offered = 0;
        for (var i = 0; i < 4000; i++)
            offered += Chests.MaybeOffer(h.Ctx(), Round, h.P(1), true) is null ? 0 : 1;
        Assert.InRange(offered / 4000.0, 0.56, 0.64);
    }

    [Fact]
    public void Nobody_is_bottom_while_everyone_is_tied()
    {
        var h = new RoundHarness(10);
        Assert.DoesNotContain(h.State.Players, p => Chests.IsBottom(h.State, p));
    }

    [Fact]
    public void Open_rejects_bad_slots_and_unknown_foreign_or_expired_chests()
    {
        var h = new RoundHarness(2);
        h.P(1).ChestProbeWanted = true;
        var id = Chests.MaybeOffer(h.Ctx(), Round, h.P(1), true)!.ChestId;

        Assert.Equal(HubErrorCode.Invalid, Code(() => Chests.Open(h.Ctx(), h.P(1), id, 3)));
        Assert.Equal(HubErrorCode.Expired, Code(() => Chests.Open(h.Ctx(), h.P(1), "c99", 0)));
        Assert.Equal(HubErrorCode.Expired, Code(() => Chests.Open(h.Ctx(), h.P(2), id, 0)));
        Assert.Equal(HubErrorCode.Expired, Code(() => Chests.Open(h.Ctx(h.Now.AddMilliseconds(h.Options.GapMs)), h.P(1), id, 0)));
        Assert.Single(h.State.Chests);

        Chests.Open(h.Ctx(), h.P(1), id, 0);
        Assert.Equal(HubErrorCode.Expired, Code(() => Chests.Open(h.Ctx(), h.P(1), id, 0)));
    }

    [Fact]
    public void ExpireDue_drops_only_due_chests()
    {
        var h = new RoundHarness(2);
        h.State.Chests.Add(new ChestState { ChestId = "c1", PlayerId = "p1", ExpiresAt = h.Now });
        h.State.Chests.Add(new ChestState { ChestId = "c2", PlayerId = "p2", ExpiresAt = h.Now.AddMilliseconds(1) });
        Chests.ExpireDue(h.Ctx());
        Assert.Equal("c2", Assert.Single(h.State.Chests).ChestId);
    }

    [Fact]
    public void Contents_follow_the_odds()
    {
        var h = new RoundHarness(3);
        var counts = new Dictionary<string, int>();
        const int trials = 6000;
        for (var i = 0; i < trials; i++)
        {
            // p3 is always last: someone is above, and that player is not the teacher.
            h.P(1).Score = 100_000;
            h.P(2).Score = 50_000;
            h.P(3).Score = 0;
            h.State.Chests.Add(new ChestState { ChestId = $"x{i}", PlayerId = "p3", ExpiresAt = h.Now.AddSeconds(5) });
            var item = Chests.Open(h.Ctx(), h.P(3), $"x{i}", i % 3);
            var name = item.GetType().Name;
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }

        double Share(string n) => counts.GetValueOrDefault(n) / (double)trials;
        Assert.InRange(Share(nameof(ChestCoins)), 0.45, 0.55);
        Assert.InRange(Share(nameof(ChestX2)), 0.12, 0.18);
        Assert.InRange(Share(nameof(ChestShield)), 0.12, 0.18);
        Assert.InRange(Share(nameof(ChestTake)), 0.12, 0.18);
        Assert.InRange(Share(nameof(ChestSwap)), 0.03, 0.07);
        Assert.Equal(0, counts.GetValueOrDefault(nameof(ChestProbe)));
    }

    /// <summary>Opens chests on fresh rooms (seed by seed) until the wanted item comes out.</summary>
    private static (RoundHarness H, T Item) OpenUntil<T>(Action<RoundHarness> arrange, int opener = 2) where T : ChestItem
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var h = new RoundHarness(3, seed: seed);
            arrange(h);
            h.State.Chests.Add(new ChestState { ChestId = "c1", PlayerId = h.P(opener).PlayerId, ExpiresAt = h.Now.AddSeconds(5) });
            if (Chests.Open(h.Ctx(), h.P(opener), "c1", 0) is T item)
                return (h, item);
        }

        throw new InvalidOperationException($"No {typeof(T).Name} in 2000 seeds.");
    }

    [Fact]
    public void Coins_add_100_to_400_points()
    {
        var (h, coins) = OpenUntil<ChestCoins>(_ => { });
        Assert.InRange(coins.Amount, 100, 400);
        Assert.Equal(0, coins.Amount % 50);
        Assert.Equal(coins.Amount, h.P(2).Score);
    }

    [Fact]
    public void X2_and_shield_go_to_the_inventory()
    {
        var (h, _) = OpenUntil<ChestX2>(_ => { });
        Assert.Equal(1, h.P(2).Inventory.X2);
        Assert.Equal(new Inventory(0, 1, false), h.Out.Payloads<Inventory>(h.PlayerEvents(2, "Inventory")).Single());

        var (h2, _) = OpenUntil<ChestShield>(_ => { });
        Assert.Equal(1, h2.P(2).Inventory.Shields);
        Assert.Equal(new Inventory(1, 0, false), h2.Out.Payloads<Inventory>(h2.PlayerEvents(2, "Inventory")).Single());
    }

    [Fact]
    public void Take_moves_points_from_the_player_just_above()
    {
        var (h, take) = OpenUntil<ChestTake>(h =>
        {
            h.P(1).Score = 5000;
            h.P(2).Score = 1000;
            h.P(3).Score = 2000;
        });
        Assert.Equal(h.P(3).Nick, take.FromNick);           // 2000 is just above 1000
        Assert.InRange(take.Amount, 100, 300);
        Assert.Equal(1000 + take.Amount, h.P(2).Score);
        Assert.Equal(2000 - take.Amount, h.P(3).Score);
        Assert.Equal(5000, h.P(1).Score);
    }

    [Fact]
    public void The_victims_shield_absorbs_a_take()
    {
        var (h, take) = OpenUntil<ChestTake>(h =>
        {
            h.P(1).Score = 2000;
            h.P(1).Inventory.Shields = 1;
        });
        Assert.Equal(0, take.Amount);
        Assert.Equal(h.P(1).Nick, take.FromNick);
        Assert.Equal(2000, h.P(1).Score);
        Assert.Equal(0, h.P(1).Inventory.Shields);
        Assert.Equal(new Inventory(0, 0, false), h.Out.Payloads<Inventory>(h.PlayerEvents(1, "Inventory")).Single());
    }

    [Fact]
    public void Swap_trades_scores_with_the_player_just_above_but_never_the_teacher()
    {
        var (h, swap) = OpenUntil<ChestSwap>(h =>
        {
            h.P(1).Score = 3000;
            h.P(3).Score = 1500;
        });
        Assert.Equal(h.P(3).Nick, swap.WithNick);
        Assert.Equal(1500, h.P(2).Score);
        Assert.Equal(0, h.P(3).Score);
        Assert.Equal(2, h.P(2).Rank);

        // With the teacher just above, the swap never happens (coins instead).
        for (ulong seed = 1; seed < 300; seed++)
        {
            var t = new RoundHarness(3, seed: seed);
            t.P(3).IsTeacher = true;
            t.P(3).Score = 1500;
            t.State.Chests.Add(new ChestState { ChestId = "c1", PlayerId = "p2", ExpiresAt = t.Now.AddSeconds(5) });
            var item = Chests.Open(t.Ctx(), t.P(2), "c1", 1);
            Assert.IsNotType<ChestSwap>(item);
            if (item is not ChestTake)
                Assert.Equal(1500, t.P(3).Score);
        }
    }

    [Fact]
    public void The_leader_gets_coins_instead_of_take_or_swap()
    {
        for (ulong seed = 1; seed < 300; seed++)
        {
            var h = new RoundHarness(3, seed: seed);
            h.P(2).Score = 9000;
            h.State.Chests.Add(new ChestState { ChestId = "c1", PlayerId = "p2", ExpiresAt = h.Now.AddSeconds(5) });
            var item = Chests.Open(h.Ctx(), h.P(2), "c1", 1);
            Assert.IsNotType<ChestTake>(item);
            Assert.IsNotType<ChestSwap>(item);
            Assert.Equal(0, h.P(1).Score + h.P(3).Score);
        }
    }

    [Fact]
    public void Just_above_is_the_lowest_higher_score()
    {
        var h = new RoundHarness(5);
        int[] scores = [900, 100, 500, 500, 2000];
        for (var i = 0; i < 5; i++)
            h.State.Players[i].Score = scores[i];
        Assert.Equal("p4", Chests.JustAbove(h.State, h.P(2))!.PlayerId);   // tie at 500: later join is closer
        Assert.Equal("p1", Chests.JustAbove(h.State, h.P(3))!.PlayerId);
        Assert.Null(Chests.JustAbove(h.State, h.P(5)));
    }

    [Fact]
    public void Close_offers_chests_only_to_eligible_players()
    {
        var h = new RoundHarness(20);
        h.P(20).ChestProbeWanted = true;
        h.P(19).ChestProbeWanted = true;
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        for (var i = 1; i <= 10; i++)
            h.Answer(i, h.RightTap(i));
        h.Answer(20, h.RightTap(20));
        h.Close();

        Assert.All(Enumerable.Range(11, 9), i => Assert.Null(h.Entry(i).ChestId));
        Assert.True(h.P(19).ChestProbeWanted); // timed out: the armed chest waits for a correct answer
        Assert.NotNull(h.Entry(20).ChestId);
        Assert.True(h.State.Chests.Single(c => c.PlayerId == "p20").ProbeArmed);
        Assert.All(h.State.Chests, c => Assert.Equal(h.Round.EndsAt.AddMilliseconds(h.Options.GapMs), c.ExpiresAt));
        var offered = Enumerable.Range(1, 10).Where(i => h.Entry(i).ChestId is not null).ToList();
        Assert.All(offered, i => Assert.Contains(h.State.Chests, c => c.ChestId == h.Entry(i).ChestId && c.PlayerId == h.P(i).PlayerId));
    }
}
