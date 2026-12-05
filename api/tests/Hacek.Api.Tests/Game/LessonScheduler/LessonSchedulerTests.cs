using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Json;
using Scheduler = Hacek.Api.Features.Game.Domain.LessonScheduler;

// Namespace differs from the folder on purpose: a namespace named LessonScheduler would shadow the
// Domain type for every test under Hacek.Api.Tests.Game.
namespace Hacek.Api.Tests.Game.Scheduling;

public class LessonSchedulerTests
{
    private static readonly GameOptions Defaults = new();

    private static RoundPlan Plan(int minutes, ulong seed = 42, GameOptions? options = null) =>
        Scheduler.BuildPlan(new HostSettings(8, minutes, true, true), options ?? Defaults, new SeededRandom(new RngState { Seed = seed }));

    public static TheoryData<int, int> Counts => new() { { 10, 9 }, { 20, 18 }, { 25, 22 } };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Round_count_is_the_most_slots_that_fit_the_budget(int minutes, int expected)
    {
        Assert.Equal(expected, Scheduler.RoundCount(minutes, Defaults));
        Assert.Equal(expected, Plan(minutes).Rounds.Count);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(25)]
    public void Planned_slots_fit_the_budget_and_one_more_would_not(int minutes)
    {
        var plan = Plan(minutes);
        var cost = plan.Rounds.Sum(r => Scheduler.SlotCostMs(r.Kind, Defaults));
        var budget = Scheduler.BudgetMs(minutes, Defaults);
        Assert.True(cost <= budget, $"{cost} > {budget}");
        Assert.True(cost + Scheduler.SlotCostMs(RoundKind.TapFlag, Defaults) > budget);
    }

    [Theory]
    [InlineData(10, 1UL)]
    [InlineData(20, 2UL)]
    [InlineData(25, 3UL)]
    [InlineData(20, 77UL)]
    public void Modes_follow_common_personal_personal(int minutes, ulong seed)
    {
        foreach (var r in Plan(minutes, seed).Rounds)
            Assert.Equal((r.Index - 1) % 3 == 0 ? RoundMode.Common : RoundMode.Personal, r.Mode);
    }

    [Fact]
    public void Indexes_are_one_based_and_contiguous()
    {
        var plan = Plan(20);
        Assert.Equal(Enumerable.Range(1, plan.Rounds.Count), plan.Rounds.Select(r => r.Index));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    [InlineData(99UL)]
    public void Kind_blocks_are_2_or_3_rounds_and_change_kind(ulong seed)
    {
        var kinds = Scheduler.KindBlocks(22, new SeededRandom(new RngState { Seed = seed }));
        Assert.Equal(22, kinds.Count);
        Assert.Equal(RoundKind.TapFlag, kinds[0]);

        var runs = new List<(RoundKind Kind, int Length)>();
        foreach (var k in kinds)
        {
            if (runs.Count > 0 && runs[^1].Kind == k)
                runs[^1] = (k, runs[^1].Length + 1);
            else
                runs.Add((k, 1));
        }

        for (var i = 0; i < runs.Count; i++)
        {
            var isLast = i == runs.Count - 1;
            Assert.InRange(runs[i].Length, isLast ? 1 : 2, 3);
            Assert.DoesNotContain(runs[i].Kind, new[] { RoundKind.Team, RoundKind.Domain });
        }
    }

    [Fact]
    public void Block_kinds_follow_the_weights_roughly()
    {
        var rng = new SeededRandom(new RngState { Seed = 5 });
        var counts = Enum.GetValues<RoundKind>().ToDictionary(k => k, _ => 0);
        for (var i = 0; i < 300; i++)
            foreach (var k in Scheduler.KindBlocks(25, rng).Skip(3))
                counts[k]++;
        Assert.True(counts[RoundKind.TapFlag] > counts[RoundKind.Bet]);
        Assert.True(counts[RoundKind.Var] > counts[RoundKind.Bet]);
        Assert.True(counts[RoundKind.Bet] > 0);
        Assert.Equal(0, counts[RoundKind.Team] + counts[RoundKind.Domain]);
    }

    [Theory]
    [InlineData(10, 11UL)]
    [InlineData(20, 12UL)]
    [InlineData(25, 13UL)]
    public void Round_one_is_a_common_tapFlag(int minutes, ulong seed)
    {
        var first = Plan(minutes, seed).Rounds[0];
        Assert.Equal(RoundKind.TapFlag, first.Kind);
        Assert.Equal(RoundMode.Common, first.Mode);
        Assert.Empty(first.Modifiers);
        Assert.False(first.SecretLabel);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(25)]
    public void One_team_round_on_the_common_slot_nearest_the_middle(int minutes)
    {
        var plan = Plan(minutes);
        var n = plan.Rounds.Count;
        var team = Assert.Single(plan.Rounds, r => r.Kind == RoundKind.Team);
        Assert.Equal(RoundMode.Common, team.Mode);
        var nearest = plan.Rounds.Where(r => r.Mode == RoundMode.Common && r.Index > 1)
            .Min(r => Math.Abs(r.Index - n / 2.0));
        Assert.Equal(nearest, Math.Abs(team.Index - n / 2.0));
    }

    [Theory]
    [InlineData(10, 1UL)]
    [InlineData(20, 2UL)]
    [InlineData(25, 3UL)]
    [InlineData(25, 4UL)]
    public void Two_domain_rounds_on_personal_slots_in_the_first_and_last_third(int minutes, ulong seed)
    {
        var plan = Plan(minutes, seed);
        var n = plan.Rounds.Count;
        var domains = plan.Rounds.Where(r => r.Kind == RoundKind.Domain).ToList();
        Assert.Equal(2, domains.Count);
        Assert.All(domains, d => Assert.Equal(RoundMode.Personal, d.Mode));
        Assert.True(domains[0].Index <= n / 3.0);
        Assert.True(domains[1].Index > 2 * n / 3.0);
    }

    [Fact]
    public void Short_plans_have_no_domain_rounds()
    {
        var options = new GameOptions { RoundSeconds = 120, DomainRoundSeconds = 120 };
        var plan = Plan(10, options: options);
        Assert.True(plan.Rounds.Count < Scheduler.MinRoundsForDomain);
        Assert.DoesNotContain(plan.Rounds, r => r.Kind == RoundKind.Domain);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(25)]
    public void Shops_follow_rounds_at_one_and_two_thirds(int minutes)
    {
        var plan = Plan(minutes);
        var n = plan.Rounds.Count;
        Assert.Equal(new[] { n / 3, 2 * n / 3 }, plan.Rounds.Where(r => r.ShopAfter).Select(r => r.Index));
    }

    [Theory]
    [InlineData(10, 21UL)]
    [InlineData(20, 22UL)]
    [InlineData(25, 23UL)]
    public void Modifiers_start_at_round_3_and_flip_follows_the_second_shop(int minutes, ulong seed)
    {
        var plan = Plan(minutes, seed);
        var n = plan.Rounds.Count;
        Assert.All(plan.Rounds.Take(2), r =>
        {
            Assert.Empty(r.Modifiers);
            Assert.False(r.SecretLabel);
        });
        var flips = plan.Rounds.Where(r => r.Modifiers.Contains(Modifier.Flip)).ToList();
        Assert.Equal(2 * n / 3 + 1, Assert.Single(flips).Index);
        Assert.All(plan.Rounds, r => Assert.True(r.Modifiers.Count(m => m != Modifier.Flip) <= 1));
    }

    [Fact]
    public void Modifiers_and_secret_labels_appear_with_about_a_quarter_chance()
    {
        int rounds = 0, modified = 0, secret = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            foreach (var r in Plan(25, seed).Rounds.Skip(2))
            {
                rounds++;
                modified += r.Modifiers.Any(m => m != Modifier.Flip) ? 1 : 0;
                secret += r.SecretLabel ? 1 : 0;
            }
        }

        Assert.InRange(modified / (double)rounds, 0.17, 0.33);
        Assert.InRange(secret / (double)rounds, 0.17, 0.33);
    }

    [Fact]
    public void Same_seed_gives_the_same_plan()
    {
        var a = JsonSerializer.Serialize(Plan(20, 7), HacekJson.Options);
        var b = JsonSerializer.Serialize(Plan(20, 7), HacekJson.Options);
        var c = JsonSerializer.Serialize(Plan(20, 8), HacekJson.Options);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void Window_unlocks_after_the_reading_delay()
    {
        var start = TestKit.LessonStart;
        var (unlock, ends) = Scheduler.Window(start, RoundKind.TapFlag, Defaults);
        Assert.Equal(start.AddMilliseconds(1500), unlock);
        Assert.Equal(unlock.AddSeconds(60), ends);

        var (dUnlock, dEnds) = Scheduler.Window(start, RoundKind.Domain, Defaults);
        Assert.Equal(start.AddMilliseconds(1500), dUnlock);
        Assert.Equal(dUnlock.AddSeconds(8), dEnds);
    }

    [Fact]
    public void Fits_only_when_the_round_ends_by_the_hard_reveal()
    {
        var start = TestKit.LessonStart;
        var hard = start.AddMilliseconds(61_500);
        Assert.True(Scheduler.Fits(start, RoundKind.TapFlag, hard, Defaults));
        Assert.False(Scheduler.Fits(start.AddMilliseconds(1), RoundKind.TapFlag, hard, Defaults));
        Assert.True(Scheduler.Fits(start.AddSeconds(50), RoundKind.Domain, hard, Defaults));
    }
}
