using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

public sealed class ManagedEngineTests
{
    private static readonly EngineConfig Config = EngineConfig.Default;
    private static readonly ClassStats Neutral = ClassStats.Neutral(Config);

    [Theory]
    [InlineData("thompson", "managed:thompson", typeof(ThompsonPolicy))]
    [InlineData("rule", "managed:rule", typeof(RulePolicy))]
    [InlineData("classBandit", "managed:classBandit", typeof(ClassBanditPolicy))]
    [InlineData(" ClassBandit ", "managed:classBandit", typeof(ClassBanditPolicy))]
    public void Create_maps_the_config_value_to_a_policy(string value, string name, Type policy)
    {
        var engine = ManagedEngine.Create(value);
        Assert.Equal(name, engine.Name);
        Assert.IsType(policy, engine.Policy);
    }

    [Fact]
    public void Create_rejects_unknown_policies()
    {
        Assert.Throws<ArgumentException>(() => ManagedEngine.Create("random"));
        Assert.Throws<ArgumentException>(() => new ManagedEngine(new ThompsonPolicy(),
            new BetaThetaSampler(Config), Config with { PriorAlpha = 0 }));
    }

    [Theory]
    [InlineData(Outcome.Fell, 1.0, 1.0, 0.0)]
    [InlineData(Outcome.Partial, 1.0, 0.5, 0.5)]
    [InlineData(Outcome.Resisted, 1.0, 0.0, 1.0)]
    [InlineData(Outcome.Verified, 1.0, 0.0, 1.0)]
    [InlineData(Outcome.Fell, EngineConstants.QuizWeight, 0.5, 0.0)]
    [InlineData(Outcome.Partial, EngineConstants.QuizWeight, 0.25, 0.25)]
    [InlineData(Outcome.Resisted, EngineConstants.QuizWeight, 0.0, 0.5)]
    public void Update_adds_weighted_outcome_values(Outcome outcome, double weight, double dAlpha, double dBeta)
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);

        engine.Update(arms, Arm.Authority, outcome, weight);

        Assert.Equal(1.0 + dAlpha, arms.Alpha[(int)Arm.Authority], 12);
        Assert.Equal(1.0 + dBeta, arms.Beta[(int)Arm.Authority], 12);
        Assert.Equal(1, arms.Events[(int)Arm.Authority]);
        Assert.True(arms.IsTouched(Arm.Authority));
        Assert.Equal(1, arms.Events.Sum());
    }

    [Fact]
    public void Timeout_changes_nothing()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);

        engine.Update(arms, Arm.Crowd, Outcome.Timeout, EngineConstants.ProbeWeight);

        Assert.All(arms.Alpha, a => Assert.Equal(1.0, a));
        Assert.All(arms.Beta, b => Assert.Equal(1.0, b));
        Assert.All(arms.Events, e => Assert.Equal(0, e));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Update_rejects_invalid_weights(double weight)
    {
        var engine = ManagedEngine.Create("thompson");
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            engine.Update(PlayerArms.Fresh(Config), Arm.Urgency, Outcome.Fell, weight));
    }

    [Fact]
    public void Corrupt_arms_are_rejected()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = new PlayerArms { Alpha = [1, 1] };
        Assert.Throws<ArgumentException>(() => engine.Update(arms, Arm.Urgency, Outcome.Fell, 1));
        Assert.Throws<ArgumentException>(() => engine.Pick(arms, Neutral, new SplitMixSource(1)));
    }

    [Fact]
    public void Class_mean_averages_raw_posterior_means_over_players_who_touched_the_arm()
    {
        var engine = ManagedEngine.Create("thompson");
        var a = PlayerArms.Fresh(Config);
        var b = PlayerArms.Fresh(Config);
        var c = PlayerArms.Fresh(Config); // touches nothing
        engine.Update(a, Arm.Urgency, Outcome.Fell, 1.0);     // urgency 2/1 → 2/3
        engine.Update(b, Arm.Urgency, Outcome.Resisted, 1.0); // urgency 1/2 → 1/3
        engine.Update(b, Arm.Reward, Outcome.Fell, 0.5);      // reward 1.5/1 → 0.6

        var cls = engine.Class([a, b, c]);

        Assert.Equal(3, cls.Players);
        Assert.Equal(0.5, cls.Mean[(int)Arm.Urgency], 12);
        Assert.Equal(0.6, cls.Mean[(int)Arm.Reward], 12);
        Assert.Equal(0.5, cls.Mean[(int)Arm.Crowd], 12); // nobody touched it
        // Pooled = start + Σ evidence.
        Assert.Equal(2.0, cls.Pooled.Alpha[(int)Arm.Urgency], 12);
        Assert.Equal(2.0, cls.Pooled.Beta[(int)Arm.Urgency], 12);
        Assert.Equal(2, cls.Pooled.Events[(int)Arm.Urgency]);
        Assert.Equal(1.5, cls.Pooled.Alpha[(int)Arm.Reward], 12);
        Assert.Equal(1.0, cls.Pooled.Beta[(int)Arm.Reward], 12);
    }

    [Fact]
    public void Class_of_nobody_is_neutral()
    {
        var cls = ManagedEngine.Create("thompson").Class([]);
        Assert.All(cls.Mean, m => Assert.Equal(0.5, m));
        Assert.Equal(0, cls.Players);
        Assert.All(cls.Pooled.Alpha, a => Assert.Equal(1.0, a));
    }

    [Fact]
    public void Posterior_mean_blends_the_class_mean()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        engine.Update(arms, Arm.Friend, Outcome.Fell, 1.0); // α 2, β 1
        var cls = new ClassStats([0.5, 0.5, 0.5, 0.5, 0.25, 0.5], PlayerArms.Fresh(Config), 12);

        // αEff = 2 + 2·0.25 = 2.5; βEff = 1 + 2·0.75 = 2.5 → 0.5
        Assert.Equal(0.5, engine.PosteriorMean(arms, Arm.Friend, cls), 12);
        // Neutral: (2 + 1) / (3 + 1 + 1) = 0.6
        Assert.Equal(0.6, engine.PosteriorMean(arms, Arm.Friend, Neutral), 12);
        // Fresh arm with neutral class → 0.5
        Assert.Equal(0.5, engine.PosteriorMean(arms, Arm.Crowd, Neutral), 12);
    }

    [Fact]
    public void Level_follows_the_mean_posterior_thresholds()
    {
        var engine = ManagedEngine.Create("thompson");

        Assert.Equal(2, engine.Level(PlayerArms.Fresh(Config), Neutral)); // p̄ = 0.5

        var faller = PlayerArms.Fresh(Config);
        foreach (var arm in Enum.GetValues<Arm>())
            engine.Update(faller, arm, Outcome.Fell, 1.0); // each arm (2+1)/(3+2) = 0.6 → level 1 (≥ 0.6)
        Assert.Equal(1, engine.Level(faller, Neutral));

        var resister = PlayerArms.Fresh(Config);
        foreach (var arm in Enum.GetValues<Arm>())
        {
            engine.Update(resister, arm, Outcome.Resisted, 1.0);
            engine.Update(resister, arm, Outcome.Resisted, 1.0); // each arm 2/(2+4) = 0.333 → level 3
        }
        Assert.Equal(3, engine.Level(resister, Neutral));

        var middle = PlayerArms.Fresh(Config);
        foreach (var arm in Enum.GetValues<Arm>())
            engine.Update(middle, arm, Outcome.Resisted, EngineConstants.QuizWeight); // each arm 2/4.5 = 0.44 → level 2
        Assert.Equal(2, engine.Level(middle, Neutral));
    }

    [Fact]
    public void Level_uses_the_class_blend()
    {
        var engine = ManagedEngine.Create("thompson");
        var fallingClass = new ClassStats([1, 1, 1, 1, 1, 1], PlayerArms.Fresh(Config), 20);
        // Fresh player in a class that falls for everything: (1+2)/(1+2+1) = 0.75 → level 1.
        Assert.Equal(1, engine.Level(PlayerArms.Fresh(Config), fallingClass));
    }

    [Fact]
    public void Main_arm_needs_at_least_two_events()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        engine.Update(arms, Arm.Reward, Outcome.Fell, 1.0);
        engine.Update(arms, Arm.Reward, Outcome.Fell, 1.0);       // α 3, β 1 → blended 4/6
        engine.Update(arms, Arm.Urgency, Outcome.Fell, 1.0);      // 1 event: not eligible
        engine.Update(arms, Arm.LossFear, Outcome.Fell, 1.0);
        engine.Update(arms, Arm.LossFear, Outcome.Resisted, 0.5); // α 2, β 1.5 → blended 3/5.5

        Assert.Equal(Arm.Reward, engine.MainArm(arms, Neutral));

        var single = PlayerArms.Fresh(Config);
        engine.Update(single, Arm.Crowd, Outcome.Fell, 1.0);
        engine.Update(single, Arm.Crowd, Outcome.Fell, 1.0);
        engine.Update(single, Arm.Crowd, Outcome.Fell, 1.0);
        engine.Update(single, Arm.Friend, Outcome.Resisted, 1.0);
        engine.Update(single, Arm.Friend, Outcome.Resisted, 1.0);
        engine.Update(single, Arm.Urgency, Outcome.Timeout, 1.0);
        engine.Update(single, Arm.Urgency, Outcome.Timeout, 1.0);
        Assert.Equal(Arm.Crowd, engine.MainArm(single, Neutral));

        var fresh = PlayerArms.Fresh(Config);
        engine.Update(fresh, Arm.Crowd, Outcome.Fell, 1.0); // only 1 event
        Assert.Null(engine.MainArm(fresh, Neutral));
    }

    [Fact]
    public void Main_arm_is_null_when_the_top_mean_arm_has_one_event()
    {
        // api/CLAUDE.md: argmax of the posterior mean, only if THAT arm has ≥ 2 events. A weaker but
        // better-supported arm is not named instead.
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        engine.Update(arms, Arm.Urgency, Outcome.Fell, 1.0);      // 1 event, highest mean
        engine.Update(arms, Arm.Friend, Outcome.Resisted, 0.5);
        engine.Update(arms, Arm.Friend, Outcome.Partial, 0.5);    // 2 events, lower mean

        Assert.Null(engine.MainArm(arms, Neutral));

        engine.Update(arms, Arm.Urgency, Outcome.Fell, 1.0);      // now 2 events
        Assert.Equal(Arm.Urgency, engine.MainArm(arms, Neutral));
    }

    [Fact]
    public void Main_arm_is_null_when_an_untouched_arm_has_the_top_mean()
    {
        // Every touched arm resisted: an untouched arm (prior mean) is the argmax, with 0 events → null.
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        engine.Update(arms, Arm.Reward, Outcome.Resisted, 1.0);
        engine.Update(arms, Arm.Reward, Outcome.Resisted, 1.0);
        Assert.Null(engine.MainArm(arms, Neutral));
    }

    [Fact]
    public void Main_arm_ties_go_to_the_lowest_index()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        foreach (var arm in new[] { Arm.Crowd, Arm.Authority })
        {
            engine.Update(arms, arm, Outcome.Fell, 1.0);
            engine.Update(arms, arm, Outcome.Fell, 1.0);
        }
        Assert.Equal(Arm.Authority, engine.MainArm(arms, Neutral));
    }

    [Fact]
    public void Warm_up_visits_every_arm_in_order_first()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        var rng = new SplitMixSource(11);
        var picks = new List<Arm>();

        for (var k = 0; k < EngineConstants.ArmCount; k++)
        {
            var arm = engine.Pick(arms, Neutral, rng);
            picks.Add(arm);
            engine.Update(arms, arm, Outcome.Resisted, 1.0);
        }

        Assert.Equal(Enum.GetValues<Arm>(), picks);
    }

    [Fact]
    public void Last_picks_are_trimmed_to_two()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        arms.LastPicks = [Arm.Crowd, Arm.Crowd, Arm.Crowd, Arm.Friend]; // e.g. an older snapshot
        var rng = new SplitMixSource(2);

        var arm = engine.Pick(arms, Neutral, rng);

        Assert.Equal([Arm.Friend, arm], arms.LastPicks);
    }

    [Theory]
    [InlineData("thompson")]
    [InlineData("rule")]
    [InlineData("classBandit")]
    public void No_policy_picks_the_same_arm_three_times_in_a_row(string policy)
    {
        var engine = ManagedEngine.Create(policy);
        var rng = new SplitMixSource(123);
        var arms = PlayerArms.Fresh(Config);
        var others = Enumerable.Range(0, 5).Select(_ => PlayerArms.Fresh(Config)).ToList();
        // A kid who falls for urgency every time: the policies want urgency again and again.
        var history = new List<Arm>();
        for (var k = 0; k < 300; k++)
        {
            var cls = engine.Class([arms, .. others]);
            var arm = engine.Pick(arms, cls, rng);
            history.Add(arm);
            engine.Update(arms, arm, arm == Arm.Urgency ? Outcome.Fell : Outcome.Resisted, 1.0);
            engine.Update(others[k % others.Count], Arm.Urgency, Outcome.Fell, 1.0);
        }

        for (var k = 2; k < history.Count; k++)
            Assert.False(history[k] == history[k - 1] && history[k] == history[k - 2], $"3× {history[k]} at {k}");
        Assert.True(history.Count(a => a == Arm.Urgency) > history.Count / 3);
    }

    [Fact]
    public void Two_timeouts_on_an_untouched_arm_do_not_force_a_third_pick()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(Config);
        var rng = new SplitMixSource(8);

        var first = engine.Pick(arms, Neutral, rng);
        engine.Update(arms, first, Outcome.Timeout, 1.0);
        var second = engine.Pick(arms, Neutral, rng);
        engine.Update(arms, second, Outcome.Timeout, 1.0);
        var third = engine.Pick(arms, Neutral, rng);

        Assert.Equal(Arm.Urgency, first);
        Assert.Equal(Arm.Urgency, second);
        Assert.Equal(Arm.Reward, third);
    }

    [Fact]
    public void Picks_are_deterministic_for_a_seed()
    {
        static List<Arm> Run(ulong seed)
        {
            var engine = ManagedEngine.Create("thompson");
            var arms = PlayerArms.Fresh(Config);
            var rng = new SplitMixSource(seed);
            var picks = new List<Arm>();
            for (var k = 0; k < 40; k++)
            {
                var arm = engine.Pick(arms, Neutral, rng);
                picks.Add(arm);
                engine.Update(arms, arm, k % 3 == 0 ? Outcome.Fell : Outcome.Resisted, 0.5);
            }
            return picks;
        }

        Assert.Equal(Run(77), Run(77));
    }

    [Fact]
    public void Thompson_finds_the_weak_arm()
    {
        // Synthetic kid: falls for lossFear 80 %, everything else 10 %. After warm-up most picks hit lossFear.
        var engine = ManagedEngine.Create("thompson");
        var rng = new SplitMixSource(2024);
        var outcomes = new SplitMixSource(4048);
        var hits = 0;
        const int kids = 200;
        for (var kid = 0; kid < kids; kid++)
        {
            var arms = PlayerArms.Fresh(Config);
            for (var k = 0; k < 20; k++)
            {
                var arm = engine.Pick(arms, Neutral, rng);
                var p = arm == Arm.LossFear ? 0.8 : 0.1;
                engine.Update(arms, arm, outcomes.NextDouble() < p ? Outcome.Fell : Outcome.Resisted, 1.0);
            }
            if (engine.MainArm(arms, Neutral) == Arm.LossFear)
                hits++;
        }
        Assert.True(hits > kids * 0.8, $"found the weak arm for {hits}/{kids}");
    }
}
