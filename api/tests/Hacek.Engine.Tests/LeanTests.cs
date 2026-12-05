using Hacek.Engine.Lean;
using Hacek.Engine.Native;
using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

public sealed class LeanMathTests
{
    private static LeanPrior Prior()
    {
        var wa = new double[LeanPrior.WorldCount * EngineConstants.ArmCount];
        wa[0 * 6 + 1] = 0.4; // gaming → reward
        return new LeanPrior { Theta = [-0.5, -0.5, -0.5, -0.5, -0.5, -0.5], Level = [-0.6, 0.0, 0.5], WorldArm = wa };
    }

    private static PlayerArms Fresh() => PlayerArms.Fresh(EngineConfig.Default);

    [Fact]
    public void Cdf_is_accurate()
    {
        Assert.Equal(0.5, LeanMath.Cdf(0), 7);
        Assert.Equal(0.9750021, LeanMath.Cdf(1.96), 6);
        Assert.True(Math.Abs(LeanMath.Cdf(-5) / 2.8665157e-7 - 1) < 1e-4);
    }

    [Fact]
    public void Fell_raises_resisted_lowers_and_other_arms_stay()
    {
        var p = Prior();
        var a = Fresh();
        var before = LeanMath.Mean(a.LeanMu, a.LeanVar, p, 2, 0, 0);
        Assert.True(LeanMath.Update(a.LeanMu, a.LeanVar, p, 2, 0, 0, Outcome.Fell, 1.0));
        var up = LeanMath.Mean(a.LeanMu, a.LeanVar, p, 2, 0, 0);
        Assert.True(up > before);
        Assert.True(a.LeanVar[2] < LeanMath.KidVar);
        Assert.True(LeanMath.Update(a.LeanMu, a.LeanVar, p, 2, 0, 0, Outcome.Resisted, 1.0));
        Assert.True(LeanMath.Mean(a.LeanMu, a.LeanVar, p, 2, 0, 0) < up);
        Assert.Equal(0, a.LeanMu[0]);
        Assert.Equal(LeanMath.KidVar, a.LeanVar[0]);
    }

    [Fact]
    public void Timeout_and_bad_weights_change_nothing()
    {
        var p = Prior();
        var a = Fresh();
        Assert.False(LeanMath.Update(a.LeanMu, a.LeanVar, p, 0, 0, 0, Outcome.Timeout, 1.0));
        Assert.False(LeanMath.Update(a.LeanMu, a.LeanVar, p, 0, 0, 0, Outcome.Fell, double.NaN));
        Assert.False(LeanMath.Update(a.LeanMu, a.LeanVar, p, 0, 0, 0, Outcome.Fell, -1));
        Assert.All(a.LeanMu, m => Assert.Equal(0, m));
    }

    [Fact]
    public void Falling_on_obvious_content_is_stronger_evidence_than_on_subtle_content()
    {
        var p = Prior();
        var obvious = Fresh();
        var subtle = Fresh();
        LeanMath.Update(obvious.LeanMu, obvious.LeanVar, p, 0, 1, 0, Outcome.Fell, 1.0);
        LeanMath.Update(subtle.LeanMu, subtle.LeanVar, p, 0, 3, 0, Outcome.Fell, 1.0);
        Assert.True(obvious.LeanMu[0] > subtle.LeanMu[0]);
    }

    [Fact]
    public void Picked_worlds_shift_the_prior_and_average()
    {
        var p = Prior();
        Assert.Equal(-0.5 + 0.4, LeanMath.Offset(p, 1, 0, 0b1), 12);
        Assert.Equal(-0.5 + 0.2, LeanMath.Offset(p, 1, 0, 0b11), 12);
        Assert.Equal(LeanMath.Offset(p, 1, 0, 0b1), LeanMath.Offset(p, 1, 0, 0b1 | (1 << 9)), 12);
    }

    [Fact]
    public void Pick_warms_up_then_takes_the_best_allowed_arm()
    {
        var p = Prior();
        var a = Fresh();
        Span<bool> none = stackalloc bool[6];
        Assert.Equal(0, LeanMath.Pick(a.LeanMu, a.LeanVar, p, 0, none, []));
        Span<bool> all = [true, true, true, true, true, true];
        a.LeanMu[4] = 1.0;
        Assert.Equal(4, LeanMath.Pick(a.LeanMu, a.LeanVar, p, 0, all, []));
        Assert.NotEqual(4, LeanMath.Pick(a.LeanMu, a.LeanVar, p, 0, all, [Arm.Friend, Arm.Friend]));
        var b = Fresh();
        Assert.Equal(1, LeanMath.Pick(b.LeanMu, b.LeanVar, p, 0b1, all, [])); // gaming affinity decides
    }

    [Fact]
    public void Level_aims_at_a_sixty_percent_fall_chance()
    {
        var p = Prior();
        var a = Fresh();
        a.LeanMu[0] = 1.5;
        a.LeanMu[1] = -1.5;
        Assert.Equal(1, LeanMath.LevelFor(a.LeanMu, a.LeanVar, p, 0, 0)); // weak spot → obvious content
        Assert.Equal(3, LeanMath.LevelFor(a.LeanMu, a.LeanVar, p, 1, 0)); // strong spot → subtle content
    }

    [Fact]
    public void Combine_weights_the_seed_as_three_lessons_and_skips_nulls()
    {
        var seed = LeanPrior.Expert;
        var lesson = new LeanLessonAggregate
        {
            Theta = [0.5, null, 0.5, 0.5, 0.5, 0.5],
            WorldArm = new double?[36],
            Players = 20,
        };
        var p = LeanPriorMath.Combine(seed, [lesson]);
        Assert.Equal(1, p.Lessons);
        Assert.Equal((3 * seed.Theta[0] + 0.5) / 4, p.Theta[0], 12);
        Assert.Equal(seed.Theta[1], p.Theta[1], 12);
        Assert.Equal(seed.Level, p.Level);
    }
}

public sealed class LeanEngineTests
{
    private static ClassStats Neutral => ClassStats.Neutral(EngineConfig.Default);

    private static (LeanEngine Engine, InMemoryLeanPriorSource Priors, ManagedEngine Rule) Create(int minLessons)
    {
        var priors = new InMemoryLeanPriorSource();
        var rule = ManagedEngine.Create("rule");
        return (new LeanEngine(rule, priors, ManagedLeanKernel.Instance, minLessons), priors, rule);
    }

    private static LeanLessonAggregate Lesson() =>
        new() { Theta = [-0.4, -0.4, -0.4, -0.4, -0.4, -0.4], WorldArm = new double?[36], Players = 20 };

    [Fact]
    public void Gated_off_it_behaves_like_the_rule_and_still_learns()
    {
        var (lean, _, rule) = Create(minLessons: 2);
        Assert.False(lean.Active);
        Assert.Equal("lean[managed]+managed:rule", lean.Name);

        var a = PlayerArms.Fresh(EngineConfig.Default);
        var b = PlayerArms.Fresh(EngineConfig.Default);
        var rng = new SplitMixSource(7);
        for (var i = 0; i < 12; i++)
        {
            var pa = lean.Pick(a, Neutral, rng);
            var pb = rule.Pick(b, Neutral, rng);
            Assert.Equal(pb, pa);
            var outcome = i % 3 == 0 ? Outcome.Fell : Outcome.Resisted;
            lean.Update(a, pa, outcome, 1.0, 2);
            rule.Update(b, pb, outcome, 1.0);
        }
        Assert.Equal(b.Alpha, a.Alpha);
        Assert.Equal(rule.MainArm(b, Neutral), lean.MainArm(a, Neutral));
        Assert.Equal(rule.Level(b, Neutral), lean.LevelFor(a, Arm.Urgency, Neutral));
        Assert.Contains(a.LeanMu, m => m != 0); // LEAN state kept up to date for later
    }

    [Fact]
    public void Switches_on_after_enough_lessons()
    {
        var (lean, priors, _) = Create(minLessons: 2);
        priors.Record(Lesson());
        Assert.False(lean.Active);
        priors.Record(Lesson());
        Assert.True(lean.Active);

        var a = PlayerArms.Fresh(EngineConfig.Default);
        var rng = new SplitMixSource(1);
        // warm-up visits every arm once
        var seen = new HashSet<Arm>();
        for (var i = 0; i < 6; i++)
        {
            var arm = lean.Pick(a, Neutral, rng);
            seen.Add(arm);
            lean.Update(a, arm, arm == Arm.LossFear ? Outcome.Fell : Outcome.Resisted, 1.0);
        }
        Assert.Equal(6, seen.Count);
        Assert.Equal(Arm.LossFear, lean.Pick(a, Neutral, rng));
        lean.Update(a, Arm.LossFear, Outcome.Fell, 1.0);
        Assert.Equal(Arm.LossFear, lean.MainArm(a, Neutral));
        Assert.True(lean.PosteriorMean(a, Arm.LossFear, Neutral) > lean.PosteriorMean(a, Arm.Crowd, Neutral));
        // weak spot → more obvious content than a spot the kid resisted
        Assert.True(lean.LevelFor(a, Arm.LossFear, Neutral) < lean.LevelFor(a, Arm.Crowd, Neutral));
        Assert.Equal(3, lean.LevelFor(a, Arm.Crowd, Neutral));
    }

    [Fact]
    public void Lesson_aggregate_needs_ten_students_and_ten_per_cell()
    {
        var (lean, priors, _) = Create(minLessons: 20);
        lean.LessonEnded([.. Enumerable.Range(0, 9).Select(_ => PlayerArms.Fresh(EngineConfig.Default))]);
        Assert.Empty(priors.Lessons);

        var students = Enumerable.Range(0, 12).Select(i =>
        {
            var p = PlayerArms.Fresh(EngineConfig.Default);
            p.Worlds = i < 10 ? 0b1 : 0b10; // 10 gaming, 2 marketplace
            lean.Update(p, Arm.Urgency, Outcome.Fell, 1.0);
            if (i < 5)
                lean.Update(p, Arm.Reward, Outcome.Fell, 1.0); // only 5 met reward
            return p;
        }).ToList();
        lean.LessonEnded(students);

        var lesson = Assert.Single(priors.Lessons);
        Assert.Equal(10, lesson.Players);
        Assert.NotNull(lesson.Theta[(int)Arm.Urgency]);
        Assert.True(lesson.Theta[(int)Arm.Urgency] > LeanPrior.Expert.Theta[0]);
        Assert.Null(lesson.Theta[(int)Arm.Reward]);
        Assert.NotNull(lesson.WorldArm[0 * 6 + (int)Arm.Urgency]); // gaming group has 10
        Assert.Null(lesson.WorldArm[1 * 6 + (int)Arm.Urgency]);    // marketplace group has 2
        Assert.Equal(Math.Round(lesson.Theta[0]!.Value, 2), lesson.Theta[0]);
    }

    [Fact]
    public void Repairs_lean_state_from_an_old_snapshot()
    {
        var (lean, priors, _) = Create(minLessons: 0);
        var a = PlayerArms.Fresh(EngineConfig.Default);
        a.LeanMu = null!;
        a.LeanVar = [1, 1];
        a.Worlds = -1;
        lean.Update(a, Arm.Friend, Outcome.Fell, 1.0);
        Assert.Equal(6, a.LeanMu.Length);
        Assert.True(a.LeanMu[(int)Arm.Friend] > 0);
        Assert.Equal(LeanMath.WorldMaskAll, a.Worlds);
        Assert.Empty(priors.Lessons);
    }
}

/// <summary>Native LEAN vs managed LEAN (runs only with libhacek_engine.so, see <see cref="NativeLib"/>).</summary>
public sealed class LeanNativeParityTests
{
    [Fact]
    public void Missing_library_yields_null()
    {
        Assert.Null(NativeLeanKernel.TryLoad("/nonexistent/libhacek_engine.so", out var failure));
        Assert.NotNull(failure);
    }

    [Fact]
    public void Native_and_managed_agree_on_a_random_lesson()
    {
        if (NativeLib.LibraryPath is null)
            return;
        var native = NativeLeanKernel.TryLoad(NativeLib.LibraryPath, out var failure);
        Assert.True(native is not null, failure);
        var managed = ManagedLeanKernel.Instance;
        var wa = new double[36];
        for (var i = 0; i < wa.Length; i++)
            wa[i] = (i % 7 - 3) * 0.05;
        var prior = new LeanPrior { Theta = [-0.6, -0.4, -0.5, -0.3, -0.7, -0.5], Level = [-0.6, 0.0, 0.5], WorldArm = wa };
        var rng = new SplitMixSource(42);
        var outcomes = Enum.GetValues<Outcome>();

        for (var kid = 0; kid < 50; kid++)
        {
            var a = PlayerArms.Fresh(EngineConfig.Default);
            var b = PlayerArms.Fresh(EngineConfig.Default);
            a.Worlds = b.Worlds = (int)(rng.NextDouble() * 64);
            for (var step = 0; step < 13; step++)
            {
                var pa = native!.Pick(a, prior);
                var pb = managed.Pick(b, prior);
                Assert.Equal(pb, pa);
                Assert.Equal(managed.LevelFor(b, prior, pb), native.LevelFor(a, prior, pa));
                var outcome = outcomes[(int)(rng.NextDouble() * outcomes.Length)];
                var level = (int)(rng.NextDouble() * 4);
                var w = rng.NextDouble() < 0.35 ? 1.0 : 0.5;
                Assert.Equal(managed.Update(b, prior, pb, level, outcome, w), native.Update(a, prior, pa, level, outcome, w));
                foreach (var x in new[] { a, b })
                {
                    if (EngineConstants.Value(outcome) is not null)
                        x.Events[pa]++;
                    x.LastPicks.Add((Arm)pa);
                    if (x.LastPicks.Count > 2)
                        x.LastPicks.RemoveAt(0);
                }
                for (var i = 0; i < 6; i++)
                {
                    Assert.Equal(b.LeanMu[i], a.LeanMu[i], 12);
                    Assert.Equal(b.LeanVar[i], a.LeanVar[i], 12);
                }
            }
            var ma = new double[6];
            var mb = new double[6];
            native!.Means(a, prior, ma);
            managed.Means(b, prior, mb);
            for (var i = 0; i < 6; i++)
                Assert.Equal(mb[i], ma[i], 12);
        }
        Assert.Equal(0, native!.FallbackCount);
    }
}
