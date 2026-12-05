using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

public sealed class PolicyTests
{
    private static readonly EngineConfig Config = EngineConfig.Default;

    [Fact]
    public void Allowed_excludes_only_an_arm_that_filled_the_last_two_picks()
    {
        Span<bool> allowed = stackalloc bool[EngineConstants.ArmCount];

        PickRules.Allowed([], allowed);
        Assert.Equal(6, Count(allowed));

        PickRules.Allowed([Arm.Friend], allowed);
        Assert.Equal(6, Count(allowed));

        PickRules.Allowed([Arm.Friend, Arm.Crowd], allowed);
        Assert.Equal(6, Count(allowed));

        PickRules.Allowed([Arm.Crowd, Arm.Friend, Arm.Friend], allowed);
        Assert.Equal(5, Count(allowed));
        Assert.False(allowed[(int)Arm.Friend]);
    }

    [Fact]
    public void Thompson_warm_up_skips_an_untouched_arm_that_is_not_allowed()
    {
        // Case proposed by the Rust crate (engine/tests/fixtures/engine-golden-proposed.json).
        var arms = Fixtures.Touched(false, false, true, true, true, true);
        var index = new ThompsonPolicy().Pick(arms, [0.9, 0.1, 0.1, 0.1, 0.1, 0.1],
            new PickContext([Arm.Urgency, Arm.Urgency]));
        Assert.Equal(Arm.Reward, (Arm)index);
    }

    [Fact]
    public void Thompson_argmax_ties_and_nan_go_to_the_lowest_index()
    {
        var policy = new ThompsonPolicy();
        Assert.Equal(Arm.Reward, (Arm)policy.Pick(Fixtures.AllTouched(), [0.1, 0.7, 0.7, 0.2, 0.7, 0.0], new PickContext([])));
        Assert.Equal(Arm.Reward, (Arm)policy.Pick(Fixtures.AllTouched(), [double.NaN, 0.3, 0.1, 0.2, 0.3, 0.0], new PickContext([])));
    }

    [Fact]
    public void Thompson_samples_from_the_player_arms()
    {
        var sampler = new FixedThetaSampler(0.1, 0.2, 0.9, 0.3, 0.4, 0.5);
        var engine = new ManagedEngine(new ThompsonPolicy(), sampler, Config);
        var arms = Fixtures.AllTouched();
        var cls = new ClassStats([0.5, 0.5, 0.5, 0.5, 0.5, 0.5], PlayerArms.Fresh(Config), 3);

        Assert.Equal(Arm.Authority, engine.Pick(arms, cls, new SplitMixSource(1)));
        Assert.Same(arms, sampler.LastArms);
    }

    // ---- ClassBandit -------------------------------------------------------------------------------------------

    [Fact]
    public void Class_bandit_samples_from_the_pooled_class_arms_and_has_no_warm_up()
    {
        var sampler = new FixedThetaSampler(0.1, 0.2, 0.3, 0.9, 0.4, 0.5);
        var engine = new ManagedEngine(new ClassBanditPolicy(), sampler, Config);
        var fresh = PlayerArms.Fresh(Config); // untouched: Thompson would warm up on urgency
        var cls = engine.Class([fresh]);

        var arm = engine.Pick(fresh, cls, new SplitMixSource(1));

        Assert.Equal(Arm.LossFear, arm);
        Assert.Same(cls.Pooled, sampler.LastArms);
    }

    [Fact]
    public void Class_bandit_follows_the_class_not_the_child()
    {
        // The class falls for crowd; this kid falls only for reward. ClassBandit targets crowd anyway.
        var engine = ManagedEngine.Create("classBandit");
        var kid = PlayerArms.Fresh(Config);
        for (var k = 0; k < 10; k++)
            engine.Update(kid, Arm.Reward, Outcome.Fell, 1.0);
        var classmates = Enumerable.Range(0, 20).Select(_ =>
        {
            var p = PlayerArms.Fresh(Config);
            for (var k = 0; k < 3; k++)
            {
                engine.Update(p, Arm.Crowd, Outcome.Fell, 1.0);
                foreach (var other in new[] { Arm.Urgency, Arm.Reward, Arm.Authority, Arm.LossFear, Arm.Friend })
                    engine.Update(p, other, Outcome.Resisted, 1.0);
            }
            return p;
        }).ToList();
        var cls = engine.Class([kid, .. classmates]);
        var rng = new SplitMixSource(31);

        var crowd = 0;
        for (var k = 0; k < 50; k++)
        {
            kid.LastPicks.Clear();
            if (engine.Pick(kid, cls, rng) == Arm.Crowd)
                crowd++;
        }
        Assert.True(crowd >= 45, $"crowd picked {crowd}/50");
    }

    [Fact]
    public void Class_bandit_respects_the_no_3x_rule()
    {
        var index = new ClassBanditPolicy().Pick(PlayerArms.Fresh(Config), [0.1, 0.2, 0.3, 0.9, 0.4, 0.5],
            new PickContext([Arm.LossFear, Arm.LossFear]));
        Assert.Equal(Arm.Crowd, (Arm)index);
    }

    // ---- Rule ---------------------------------------------------------------------------------------------------

    public static TheoryData<double[], double[], bool[], double[]?, Arm[], Arm> RuleCases() => new()
    {
        // Same cases as engine/tests/fixtures/engine-golden-proposed.json "rulePicks".
        { [3, 1, 1, 1, 1, 1], [1, 2, 1, 2, 2, 2], [true, true, false, true, true, true], null, [], Arm.Authority },
        { [2, 2, 1, 1, 1, 1], [1.5, 2, 2, 2, 2, 2], [true, true, true, true, true, true], null, [], Arm.Urgency },
        { [2, 2, 1, 1, 1, 1], [1.5, 2, 2, 2, 2, 2], [true, true, true, true, true, true], null, [Arm.Urgency, Arm.Urgency], Arm.Reward },
        { [2, 1, 1, 1, 1, 2], [1, 2, 2, 2, 2, 1], [true, true, true, true, true, true], [0.3, 0.5, 0.5, 0.5, 0.5, 0.6], [], Arm.Crowd },
        { [2, 1, 1, 1, 1, 2], [1, 2, 2, 2, 2, 1], [true, true, true, true, true, true], null, [], Arm.Urgency },
    };

    [Theory]
    [MemberData(nameof(RuleCases))]
    public void Rule_policy_follows_the_documented_tree(double[] alpha, double[] beta, bool[] touched, double[]? classMean,
        Arm[] lastPicks, Arm expected)
    {
        var arms = new PlayerArms { Alpha = alpha, Beta = beta, Events = [.. touched.Select(t => t ? 1 : 0)] };
        ClassStats? cls = classMean is null ? null : new ClassStats(classMean, PlayerArms.Fresh(Config), 5);

        var index = new RulePolicy().Pick(arms, new double[EngineConstants.ArmCount], new PickContext(lastPicks, cls));

        Assert.Equal(expected, (Arm)index);
    }

    [Fact]
    public void Rule_policy_ignores_theta_and_never_touches_the_random_source()
    {
        var engine = ManagedEngine.Create("rule");
        var rng = new SplitMixSource(5);
        var arms = PlayerArms.Fresh(Config);
        var picks = new List<Arm>();
        for (var k = 0; k < 30; k++)
        {
            var arm = engine.Pick(arms, ClassStats.Neutral(Config), rng);
            picks.Add(arm);
            engine.Update(arms, arm, arm == Arm.Friend ? Outcome.Fell : Outcome.Resisted, 1.0);
        }

        Assert.Equal(0, rng.Calls);
        Assert.Equal(Enum.GetValues<Arm>(), picks.Take(6));
        // After warm-up: friend, friend, then the best other arm (all 0 → lowest index), and so on.
        Assert.Equal([Arm.Friend, Arm.Friend, Arm.Urgency, Arm.Friend, Arm.Friend, Arm.Urgency], picks.Skip(6).Take(6));

        var direct = new RulePolicy();
        var theta1 = direct.Pick(arms, [1, 0, 0, 0, 0, 0], new PickContext([]));
        var theta2 = direct.Pick(arms, [0, 0, 0, 0, 0, 1], new PickContext([]));
        Assert.Equal(theta1, theta2);
    }

    [Fact]
    public void Rule_fall_rate_is_weighted_by_event_weight()
    {
        var engine = ManagedEngine.Create("rule");
        var arms = PlayerArms.Fresh(Config);
        engine.Update(arms, Arm.Urgency, Outcome.Fell, EngineConstants.QuizWeight);
        engine.Update(arms, Arm.Urgency, Outcome.Fell, EngineConstants.QuizWeight);
        engine.Update(arms, Arm.Urgency, Outcome.Resisted, EngineConstants.QuizWeight);

        var rule = new RulePolicy();
        Assert.Equal(2.0 / 3.0, rule.FallRate(arms, (int)Arm.Urgency), 12);
        Assert.Equal(0.0, rule.FallRate(arms, (int)Arm.Reward), 12);
    }

    private static int Count(ReadOnlySpan<bool> flags)
    {
        var n = 0;
        foreach (var f in flags)
            if (f)
                n++;
        return n;
    }
}
