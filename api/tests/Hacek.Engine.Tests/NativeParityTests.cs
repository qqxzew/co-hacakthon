using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Engine.Native;
using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

/// <summary>Finds libhacek_engine.so: HACEK_NATIVE_LIB, else next to the test assembly. Without it the parity tests
/// return early (default CI run stays green); with HACEK_NATIVE_LIB set, a library that does not load fails them.</summary>
internal static class NativeLib
{
    public static readonly string? LibraryPath = Find();

    private static string? Find()
    {
        var env = Environment.GetEnvironmentVariable("HACEK_NATIVE_LIB");
        if (!string.IsNullOrWhiteSpace(env))
            return env;
        var local = Path.Combine(AppContext.BaseDirectory, "libhacek_engine.so");
        return File.Exists(local) ? local : null;
    }

    public static RustEngine? Engine(string policy, Action<string>? onFallback = null)
    {
        if (LibraryPath is null)
            return null;
        var engine = RustEngine.TryLoad(policy, out var failure, LibraryPath, EngineConfig.Default, onFallback);
        Assert.True(engine is not null, $"{LibraryPath} did not load: {failure}");
        return engine;
    }
}

/// <summary>Resumable uniform source (SplitMix64 over Seed + Counter·γ, same scheme as the API's SeededRandom).</summary>
internal sealed class CounterSource(ulong seed, ulong counter = 0) : IUniformSource
{
    public ulong Seed { get; } = seed;
    public ulong Counter { get; private set; } = counter;

    public double NextDouble()
    {
        Counter++;
        var z = unchecked(Seed + Counter * 0x9E3779B97F4A7C15UL);
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }
}

/// <summary>Native (Rust, P/Invoke) vs managed engine: the managed engine is the source of truth, so every deterministic
/// result must be bit-identical. Runs only when the library is available (see <see cref="NativeLib"/>).</summary>
public sealed class NativeParityTests
{
    private static readonly EngineConfig Config = EngineConfig.Default;
    private static readonly double[] Weights = [EngineConstants.ProbeWeight, EngineConstants.QuizWeight];

    // ---- always run ----------------------------------------------------------------------------------------------

    [Fact]
    public void Missing_library_yields_null_not_an_exception()
    {
        var engine = RustEngine.TryLoad("thompson", out var failure, "/nonexistent/libhacek_engine.so");
        Assert.Null(engine);
        Assert.Equal("library not found", failure);
    }

    [Fact]
    public void Unknown_policy_fails_fast_and_custom_config_is_not_native()
    {
        Assert.Throws<ArgumentException>(() => RustEngine.TryLoad("random", out _, NativeLib.LibraryPath));
        Assert.Null(RustEngine.TryLoad("thompson", out var failure, NativeLib.LibraryPath, Config with { PriorStrength = 1 }));
        Assert.Contains("EngineConfig", failure);
    }

    [Fact]
    public void Native_seed_takes_two_room_uniforms()
    {
        var rng = new CounterSource(5);
        var a = RustEngine.SeedFrom(rng);
        Assert.Equal(2UL, rng.Counter);
        Assert.Equal(a, RustEngine.SeedFrom(new CounterSource(5)));
        Assert.NotEqual(a, RustEngine.SeedFrom(rng));
    }

    // ---- parity (library required) ------------------------------------------------------------------------------

    [Theory]
    [InlineData("thompson")]
    [InlineData("rule")]
    [InlineData("classBandit")]
    public void Name_and_abi(string policy)
    {
        if (NativeLib.Engine(policy) is not { } native)
            return;
        Assert.Equal($"native:{policy}", native.Name);
    }

    [Fact]
    public void Update_matches_managed_exactly()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var managed = ManagedEngine.Create("thompson");
        var rng = new SplitMixSource(11);
        var a = PlayerArms.Fresh(Config);
        var b = PlayerArms.Fresh(Config);

        for (var k = 0; k < 2000; k++)
        {
            var arm = (Arm)(int)(rng.NextDouble() * 6);
            var outcome = (Outcome)(int)(rng.NextDouble() * 5);
            var w = Weights[k % 2];
            managed.Update(a, arm, outcome, w);
            native.Update(b, arm, outcome, w);
            Assert.Equal(a.Alpha, b.Alpha);
            Assert.Equal(a.Beta, b.Beta);
            Assert.Equal(a.Events, b.Events);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => native.Update(b, Arm.Friend, Outcome.Fell, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => native.Update(b, Arm.Friend, Outcome.Fell, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => native.Update(b, (Arm)6, Outcome.Fell, 1));
        Assert.Equal(0, native.FallbackCount);
    }

    [Fact]
    public void Class_matches_managed_exactly()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var managed = ManagedEngine.Create("thompson");
        var rng = new SplitMixSource(12);

        foreach (var size in new[] { 0, 1, 7, 30 })
        {
            var players = Enumerable.Range(0, size).Select(_ => RandomArms(rng, managed)).ToList();
            var m = managed.Class(players);
            var n = native.Class(players);
            Assert.Equal(m.Mean, n.Mean);
            Assert.Equal(m.Players, n.Players);
            Assert.Equal(m.Pooled.Alpha, n.Pooled.Alpha);
            Assert.Equal(m.Pooled.Beta, n.Pooled.Beta);
            Assert.Equal(m.Pooled.Events, n.Pooled.Events);
        }
        Assert.Equal(0, native.FallbackCount);
    }

    [Fact]
    public void Posterior_mean_level_and_main_arm_match_managed_exactly()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var managed = ManagedEngine.Create("thompson");
        var rng = new SplitMixSource(13);
        var levels = new HashSet<int>();
        var mains = new HashSet<Arm?>();

        for (var k = 0; k < 400; k++)
        {
            var arms = RandomArms(rng, managed, maxEvents: 1 + k % 25);
            if (k % 40 == 0) // a kid who falls for everything (level 1)
            {
                for (var i = 0; i < EngineConstants.ArmCount; i++)
                    for (var e = 0; e < 1 + k % 3; e++)
                        managed.Update(arms, (Arm)i, Outcome.Fell, EngineConstants.ProbeWeight);
            }
            ClassStats cls = (k % 4) switch
            {
                0 => ClassStats.Neutral(Config),
                1 => managed.Class([.. Enumerable.Range(0, 10).Select(_ => RandomArms(rng, managed))]),
                2 => new ClassStats([-0.2, 1.4, double.NaN, 0.9, 0.1, 0.5], PlayerArms.Fresh(Config), 3), // clamping
                _ => new ClassStats([0.7], PlayerArms.Fresh(Config), 1), // short list → 0.5
            };

            for (var i = 0; i < EngineConstants.ArmCount; i++)
                Assert.Equal(managed.PosteriorMean(arms, (Arm)i, cls), native.PosteriorMean(arms, (Arm)i, cls));
            var level = managed.Level(arms, cls);
            Assert.Equal(level, native.Level(arms, cls));
            var main = managed.MainArm(arms, cls);
            Assert.Equal(main, native.MainArm(arms, cls));
            levels.Add(level);
            mains.Add(main);
        }

        Assert.Equal(3, levels.Count);
        Assert.Contains(null, mains);
        Assert.True(mains.Count >= 4, "the random states should name several different main arms");
        Assert.Equal(0, native.FallbackCount);
    }

    [Fact]
    public void Main_arm_is_the_overall_argmax_then_the_event_check()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var arms = new PlayerArms { Alpha = [2, 2.5, 1, 1, 1, 1], Beta = [1, 1.5, 1, 1, 1, 1], Events = [1, 2, 0, 0, 0, 0] };
        var cls = ClassStats.Neutral(Config);
        Assert.Null(native.MainArm(arms, cls)); // urgency tops the ranking with 1 event; reward is not named instead
        arms.Events[0] = 2;
        Assert.Equal(Arm.Urgency, native.MainArm(arms, cls));
    }

    [Fact]
    public void Thompson_pick_with_given_theta_matches_the_policy()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var rng = new SplitMixSource(14);
        var policy = new ThompsonPolicy();

        for (var k = 0; k < 3000; k++)
        {
            var touched = Enumerable.Range(0, 6).Select(_ => rng.NextDouble() < 0.8).ToArray();
            // coarse θ so ties happen; occasionally NaN
            var theta = Enumerable.Range(0, 6).Select(_ => rng.NextDouble() < 0.02 ? double.NaN : Math.Round(rng.NextDouble(), 1)).ToArray();
            var last = Enumerable.Range(0, (int)(rng.NextDouble() * 4)).Select(_ => (Arm)(int)(rng.NextDouble() * 3)).ToList();

            var expected = policy.Pick(Fixtures.Touched(touched), theta, new PickContext(last));
            Assert.Equal(expected, native.PickWithTheta(touched, theta, last));
        }
    }

    [Fact]
    public void Rule_games_match_managed_pick_for_pick()
    {
        if (NativeLib.Engine("rule") is not { } native)
            return;
        var managed = ManagedEngine.Create("rule");
        var outcomes = new SplitMixSource(15);
        var rng = new CounterSource(1);
        var kidsM = Enumerable.Range(0, 30).Select(_ => PlayerArms.Fresh(Config)).ToList();
        var kidsN = Enumerable.Range(0, 30).Select(_ => PlayerArms.Fresh(Config)).ToList();

        for (var round = 0; round < 40; round++)
        {
            var clsM = managed.Class(kidsM);
            var clsN = native.Class(kidsN);
            for (var k = 0; k < kidsM.Count; k++)
            {
                var pm = managed.Pick(kidsM[k], clsM, rng);
                var pn = native.Pick(kidsN[k], clsN, rng);
                Assert.Equal(pm, pn);
                Assert.Equal(kidsM[k].LastPicks, kidsN[k].LastPicks);

                var u = outcomes.NextDouble();
                var weak = (Arm)(k % 6);
                var outcome = u < 0.05 ? Outcome.Timeout : u < (pm == weak ? 0.7 : 0.2) ? Outcome.Fell : u < 0.85 ? Outcome.Resisted : Outcome.Partial;
                var w = Weights[(round + k) % 2];
                managed.Update(kidsM[k], pm, outcome, w);
                native.Update(kidsN[k], pn, outcome, w);
            }
        }
        Assert.Equal(0UL, rng.Counter); // the rule policy never touches the room RNG
        Assert.Equal(0, native.FallbackCount);
    }

    [Fact]
    public void Rule_tie_break_on_the_class_mean_is_exact()
    {
        if (NativeLib.Engine("rule") is not { } native)
            return;
        var managed = ManagedEngine.Create("rule");
        var arms = new PlayerArms { Alpha = [2, 1, 1, 1, 1, 2], Beta = [1, 2, 2, 2, 2, 1], Events = [1, 1, 1, 1, 1, 1] };
        var cls = new ClassStats([0.5, 0.5, 0.5, 0.5, 0.5, 0.5 + 1e-12], PlayerArms.Fresh(Config), 10);
        var copy = new PlayerArms { Alpha = [.. arms.Alpha], Beta = [.. arms.Beta], Events = [.. arms.Events] };
        Assert.Equal(Arm.Crowd, managed.Pick(arms, cls, new CounterSource(0)));
        Assert.Equal(Arm.Crowd, native.Pick(copy, cls, new CounterSource(0)));
    }

    [Theory]
    [InlineData("thompson")]
    [InlineData("rule")]
    public void Warm_up_matches_managed(string policy)
    {
        if (NativeLib.Engine(policy) is not { } native)
            return;
        var managed = ManagedEngine.Create(policy);
        var a = PlayerArms.Fresh(Config);
        var b = PlayerArms.Fresh(Config);
        var neutral = ClassStats.Neutral(Config);

        // two timeouts on urgency → urgency is still untouched but not allowed a third time → reward
        for (var k = 0; k < 2; k++)
        {
            Assert.Equal(Arm.Urgency, managed.Pick(a, neutral, new CounterSource(1)));
            Assert.Equal(Arm.Urgency, native.Pick(b, neutral, new CounterSource(1)));
            managed.Update(a, Arm.Urgency, Outcome.Timeout, 1);
            native.Update(b, Arm.Urgency, Outcome.Timeout, 1);
        }
        Assert.Equal(Arm.Reward, managed.Pick(a, neutral, new CounterSource(2)));
        Assert.Equal(Arm.Reward, native.Pick(b, neutral, new CounterSource(2)));

        // then every untouched arm in order
        a = PlayerArms.Fresh(Config);
        b = PlayerArms.Fresh(Config);
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            var pm = managed.Pick(a, neutral, new CounterSource((ulong)i));
            var pn = native.Pick(b, neutral, new CounterSource((ulong)i));
            Assert.Equal((Arm)i, pm);
            Assert.Equal(pm, pn);
            managed.Update(a, pm, Outcome.Resisted, 1);
            native.Update(b, pn, Outcome.Resisted, 1);
        }
    }

    [Fact]
    public void Golden_and_proposed_fixtures_pass_natively()
    {
        if (NativeLib.Engine("thompson") is not { } thompson || NativeLib.Engine("rule") is not { } rule)
            return;

        foreach (var fixture in new[] { Fixtures.Golden(), ProposedFixture.Load() })
        {
            foreach (var c in Cases(fixture, "picks"))
            {
                var got = thompson.PickWithTheta(Fixtures.Bools(c["touched"]), Fixtures.Doubles(c["theta"]), Fixtures.Arms(c["lastPicks"]));
                Assert.Equal(Fixtures.ArmOf(c["expected"]!.GetValue<string>()), (Arm)got);
            }
            foreach (var c in Cases(fixture, "rulePicks"))
            {
                var (arms, cls) = ProposedFixture.RuleCase(c);
                Assert.Equal(Fixtures.ArmOf(c["expected"]!.GetValue<string>()), rule.Pick(arms, cls, new CounterSource(0)));
            }
            foreach (var c in Cases(fixture, "mainArms"))
            {
                var (arms, cls) = ProposedFixture.MainArmCase(c);
                Assert.Equal(ProposedFixture.Expected(c), thompson.MainArm(arms, cls));
            }
        }
    }

    [Fact]
    public void Native_thompson_is_deterministic_per_room_and_resumes_from_a_snapshot()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;

        var rng = new CounterSource(4242);
        var arms = PlayerArms.Fresh(Config);
        var picks = new List<Arm>();
        string? snapshot = null;
        ulong snapCounter = 0;
        for (var k = 0; k < 40; k++)
        {
            if (k == 20)
            {
                snapshot = JsonSerializer.Serialize(arms);
                snapCounter = rng.Counter;
            }
            var before = rng.Counter;
            var arm = native.Pick(arms, native.Class([arms]), rng);
            Assert.Equal(before + 2, rng.Counter); // exactly two room uniforms per pick, warm-up included
            picks.Add(arm);
            native.Update(arms, arm, k % 4 == 0 ? Outcome.Fell : Outcome.Resisted, EngineConstants.QuizWeight);
        }

        // restore: same room RNG state + same arms → same continuation
        var restored = JsonSerializer.Deserialize<PlayerArms>(snapshot!)!;
        var rng2 = new CounterSource(4242, snapCounter);
        for (var k = 20; k < 40; k++)
        {
            var arm = native.Pick(restored, native.Class([restored]), rng2);
            Assert.Equal(picks[k], arm);
            native.Update(restored, arm, k % 4 == 0 ? Outcome.Fell : Outcome.Resisted, EngineConstants.QuizWeight);
        }
        Assert.Equal(arms.Alpha, restored.Alpha);
        Assert.Equal(arms.LastPicks, restored.LastPicks);

        // no 3× in a row anywhere
        for (var k = 2; k < picks.Count; k++)
            Assert.False(picks[k] == picks[k - 1] && picks[k] == picks[k - 2]);
    }

    [Fact]
    public void Native_theta_follows_the_blended_beta_like_the_managed_sampler()
    {
        if (NativeLib.Engine("thompson") is not { } native)
            return;
        var arms = new PlayerArms { Alpha = [6, 1, 2, 1, 3.5, 1], Beta = [2, 4, 2, 1, 1.5, 9], Events = [3, 2, 2, 0, 2, 4] };
        var cls = new ClassStats([0.3, 0.6, 0.5, 0.8, 0.2, 0.4], PlayerArms.Fresh(Config), 12);
        var sampler = new BetaThetaSampler(Config);
        var rng = new SplitMixSource(16);
        const int n = 20000;
        var sumN = new double[6];
        var sumM = new double[6];
        Span<double> theta = stackalloc double[6];
        for (var k = 0; k < n; k++)
        {
            Assert.Equal(0, native.SampleTheta(arms, cls, (ulong)k, theta));
            for (var i = 0; i < 6; i++)
                sumN[i] += theta[i];
            sampler.Sample(arms, cls, rng, theta);
            for (var i = 0; i < 6; i++)
                sumM[i] += theta[i];
        }
        var managed = ManagedEngine.Create("thompson");
        for (var i = 0; i < 6; i++)
        {
            var expected = managed.PosteriorMean(arms, (Arm)i, cls);
            Assert.InRange(sumN[i] / n, expected - 0.01, expected + 0.01);
            Assert.InRange(sumM[i] / n, expected - 0.01, expected + 0.01);
        }
    }

    [Fact]
    public void Class_bandit_samples_the_pooled_class_and_has_no_warm_up()
    {
        if (NativeLib.Engine("classBandit") is not { } native)
            return;
        var pooled = PlayerArms.Fresh(Config);
        pooled.Alpha[(int)Arm.Friend] = 40;
        var cls = new ClassStats([0.5, 0.5, 0.5, 0.5, 0.95, 0.5], pooled, 20);
        var rng = new CounterSource(9);
        var arms = PlayerArms.Fresh(Config); // untouched player: no warm-up for ClassBandit
        var picks = new List<Arm>();
        for (var k = 0; k < 300; k++)
            picks.Add(native.Pick(arms, cls, rng));
        var friend = picks.Count(p => p == Arm.Friend);
        for (var k = 2; k < picks.Count; k++)
            Assert.False(picks[k] == picks[k - 1] && picks[k] == picks[k - 2]);
        // Friend is allowed at most 2 of every 3 picks; the pooled evidence wins every pick it is allowed.
        Assert.InRange(friend, 190, 200);
    }

    [Fact]
    public void Library_errors_fall_back_to_the_managed_result()
    {
        var reasons = new List<string>();
        if (NativeLib.Engine("rule", reasons.Add) is not { } native)
            return;
        var managed = ManagedEngine.Create("rule");
        // α = 0 is rejected by the library (HACEK_ERR_ARG); the managed engine still answers.
        var arms = new PlayerArms { Alpha = [0, 2, 1, 1, 1, 1], Beta = [1, 1, 1, 1, 1, 1], Events = [2, 2, 0, 0, 0, 0] };
        var cls = ClassStats.Neutral(Config);

        Assert.Equal(managed.PosteriorMean(arms, Arm.Reward, cls), native.PosteriorMean(arms, Arm.Reward, cls));
        Assert.Equal(managed.Level(arms, cls), native.Level(arms, cls));
        Assert.Equal(managed.MainArm(arms, cls), native.MainArm(arms, cls));
        var copy = new PlayerArms { Alpha = [.. arms.Alpha], Beta = [.. arms.Beta], Events = [.. arms.Events] };
        Assert.Equal(managed.Pick(copy, cls, new CounterSource(0)), native.Pick(arms, cls, new CounterSource(0)));
        Assert.Equal(managed.Class([copy]).Mean, native.Class([arms]).Mean);

        Assert.True(native.FallbackCount >= 5);
        Assert.Single(reasons); // reported once
        Assert.Contains("returned -2", reasons[0]);
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    private static PlayerArms RandomArms(IUniformSource rng, ManagedEngine engine, int maxEvents = 12)
    {
        var arms = PlayerArms.Fresh(Config);
        var events = (int)(rng.NextDouble() * (maxEvents + 1));
        var weak = (int)(rng.NextDouble() * 6);
        for (var k = 0; k < events; k++)
        {
            var arm = (int)(rng.NextDouble() * 6);
            var u = rng.NextDouble();
            var outcome = u < 0.05 ? Outcome.Timeout : u < (arm == weak ? 0.75 : 0.2) ? Outcome.Fell : u < 0.9 ? Outcome.Resisted : Outcome.Partial;
            engine.Update(arms, (Arm)arm, outcome, Weights[(int)(rng.NextDouble() * 2)]);
        }
        return arms;
    }

    private static IEnumerable<JsonNode> Cases(JsonObject fixture, string key) =>
        fixture[key] is JsonArray a ? a.Select(n => n!) : [];
}
