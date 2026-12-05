namespace Hacek.Engine.Lean;

/// <summary>The LEAN math behind <see cref="LeanEngine"/>: managed (<see cref="ManagedLeanKernel"/>) or native Rust.</summary>
public interface ILeanKernel
{
    /// <summary>"managed" or "native".</summary>
    string Name { get; }

    bool Update(PlayerArms arms, LeanPrior prior, int arm, int level, Outcome outcome, double weight);

    void Means(PlayerArms arms, LeanPrior prior, Span<double> output);

    int Pick(PlayerArms arms, LeanPrior prior);

    int LevelFor(PlayerArms arms, LeanPrior prior, int arm);
}

public sealed class ManagedLeanKernel : ILeanKernel
{
    public static ManagedLeanKernel Instance { get; } = new();

    public string Name => "managed";

    public bool Update(PlayerArms arms, LeanPrior prior, int arm, int level, Outcome outcome, double weight) =>
        LeanMath.Update(arms.LeanMu, arms.LeanVar, prior, arm, level, arms.Worlds, outcome, weight);

    public void Means(PlayerArms arms, LeanPrior prior, Span<double> output) =>
        LeanMath.Means(arms.LeanMu, arms.LeanVar, prior, arms.Worlds, output);

    public int Pick(PlayerArms arms, LeanPrior prior)
    {
        Span<bool> touched = stackalloc bool[EngineConstants.ArmCount];
        for (var a = 0; a < EngineConstants.ArmCount; a++)
            touched[a] = arms.Events[a] > 0;
        return LeanMath.Pick(arms.LeanMu, arms.LeanVar, prior, arms.Worlds, touched, arms.LastPicks);
    }

    public int LevelFor(PlayerArms arms, LeanPrior prior, int arm) =>
        LeanMath.LevelFor(arms.LeanMu, arms.LeanVar, prior, arm, arms.Worlds);
}

/// <summary>
/// LEAN engine (docs/decisions.md 2026-12-05): wraps the Beta engine (<paramref name="inner"/>, the rule policy) and
/// keeps both models up to date on every outcome. Picks, levels, posterior means and the main trick come from LEAN only
/// once the prior rests on at least <paramref name="minLessons"/> past lessons; before that LEAN would score below the
/// rule (simulator: 57.8 vs 60.1), so the inner engine decides. Each lesson still contributes its anonymous class
/// aggregate (≥ 10 players) at the reveal, so the switch happens by itself once enough lessons are played.
/// Not thread-safe (one room loop at a time per <see cref="PlayerArms"/>), like every engine.
/// </summary>
public sealed class LeanEngine(IEngine inner, ILeanPriorSource priors, ILeanKernel kernel, int minLessons) : IEngine
{
    private readonly IEngine _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ILeanPriorSource _priors = priors ?? throw new ArgumentNullException(nameof(priors));
    private readonly ILeanKernel _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));
    private readonly int _minLessons = Math.Max(0, minLessons);

    public string Name => $"lean[{_kernel.Name}]+{_inner.Name}";

    public IEngine Inner => _inner;

    /// <summary>True when LEAN decides (enough past lessons); false while the inner engine decides.</summary>
    public bool Active => _priors.Current.Lessons >= _minLessons;

    public void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight) => Update(arms, arm, outcome, weight, 0);

    public void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight, int level)
    {
        _inner.Update(arms, arm, outcome, weight);
        EnsureLean(arms);
        _kernel.Update(arms, Prior(), (int)arm, level is >= 0 and <= LeanPrior.LevelCount ? level : 0, outcome, weight);
    }

    public ClassStats Class(IReadOnlyCollection<PlayerArms> players) => _inner.Class(players);

    public Arm Pick(PlayerArms arms, ClassStats cls, IUniformSource rng)
    {
        if (!Active)
            return _inner.Pick(arms, cls, rng);
        ClassMath.EnsureShape(arms);
        EnsureLean(arms);
        var index = _kernel.Pick(arms, Prior());
        if (index < 0 || index >= EngineConstants.ArmCount)
            throw new InvalidOperationException($"LEAN returned arm index {index}.");
        var arm = (Arm)index;
        arms.LastPicks.Add(arm);
        var excess = arms.LastPicks.Count - EngineConstants.MaxSameArmInRow;
        if (excess > 0)
            arms.LastPicks.RemoveRange(0, excess);
        return arm;
    }

    public double PosteriorMean(PlayerArms arms, Arm arm, ClassStats cls)
    {
        if (!Active)
            return _inner.PosteriorMean(arms, arm, cls);
        Span<double> m = stackalloc double[EngineConstants.ArmCount];
        Means(arms, m);
        return m[(int)arm];
    }

    public int Level(PlayerArms arms, ClassStats cls)
    {
        if (!Active)
            return _inner.Level(arms, cls);
        Span<double> m = stackalloc double[EngineConstants.ArmCount];
        Means(arms, m);
        var mean = 0.0;
        foreach (var x in m)
            mean += x;
        mean /= EngineConstants.ArmCount;
        var config = EngineConfig.Default;
        return mean >= config.EasyAtOrAbove ? 1 : mean < config.HardBelow ? 3 : 2;
    }

    public int LevelFor(PlayerArms arms, Arm arm, ClassStats cls)
    {
        if (!Active)
            return _inner.Level(arms, cls);
        EnsureLean(arms);
        return _kernel.LevelFor(arms, Prior(), (int)arm);
    }

    public Arm? MainArm(PlayerArms arms, ClassStats cls)
    {
        if (!Active)
            return _inner.MainArm(arms, cls);
        ClassMath.EnsureShape(arms);
        Span<double> m = stackalloc double[EngineConstants.ArmCount];
        Means(arms, m);
        var best = 0;
        for (var a = 1; a < EngineConstants.ArmCount; a++)
        {
            if (m[a] > m[best] || double.IsNaN(m[best]))
                best = a;
        }
        return arms.Events[best] >= EngineConfig.Default.MainTrickMinEvents ? (Arm)best : null;
    }

    /// <summary>Records the class aggregate (only with ≥ 10 students), whether or not LEAN is active yet.</summary>
    public void LessonEnded(IReadOnlyCollection<PlayerArms> students)
    {
        ArgumentNullException.ThrowIfNull(students);
        if (Aggregate(students, Prior()) is { } lesson)
            _priors.Record(lesson);
    }

    /// <summary>
    /// The anonymous class aggregate of one lesson, or null with fewer than 10 students. Per arm: prior baseline + the
    /// mean learned deviation over students who met that arm (≥ 10 of them). Per (world, arm): prior affinity + how much
    /// the students who picked that world (≥ 10) deviate from the class on that arm. Values rounded to 2 decimals.
    /// </summary>
    public static LeanLessonAggregate? Aggregate(IReadOnlyCollection<PlayerArms> students, LeanPrior prior)
    {
        ArgumentNullException.ThrowIfNull(students);
        ArgumentNullException.ThrowIfNull(prior);
        if (students.Count < LeanLessonAggregate.MinGroup)
            return null;
        foreach (var s in students)
            EnsureLean(s);

        const int arms = EngineConstants.ArmCount;
        var classMean = new double?[arms];
        var theta = new double?[arms];
        for (var a = 0; a < arms; a++)
        {
            var met = students.Where(s => s.Events[a] > 0).Select(s => s.LeanMu[a]).ToList();
            if (met.Count < LeanLessonAggregate.MinGroup)
                continue;
            classMean[a] = met.Average();
            theta[a] = Round(prior.Theta[a] + met.Average());
        }

        var worldArm = new double?[LeanPrior.WorldCount * arms];
        for (var w = 0; w < LeanPrior.WorldCount; w++)
        {
            var group = students.Where(s => (s.Worlds & (1 << w)) != 0).ToList();
            if (group.Count < LeanLessonAggregate.MinGroup)
                continue;
            for (var a = 0; a < arms; a++)
            {
                var met = group.Where(s => s.Events[a] > 0).Select(s => s.LeanMu[a]).ToList();
                if (classMean[a] is not { } all || met.Count < LeanLessonAggregate.MinGroup)
                    continue;
                worldArm[w * arms + a] = Round(prior.WorldArm[w * arms + a] + met.Average() - all);
            }
        }

        return new LeanLessonAggregate
        {
            Theta = theta,
            WorldArm = worldArm,
            Players = (int)Math.Round(students.Count / 10.0, MidpointRounding.AwayFromZero) * 10,
        };
    }

    private void Means(PlayerArms arms, Span<double> output)
    {
        EnsureLean(arms);
        _kernel.Means(arms, Prior(), output);
    }

    private LeanPrior Prior()
    {
        var p = _priors.Current;
        return p.IsValid() ? p : LeanPrior.Expert;
    }

    /// <summary>Repairs LEAN state from an old or corrupt snapshot (missing arrays, non-finite values).</summary>
    internal static void EnsureLean(PlayerArms arms)
    {
        ArgumentNullException.ThrowIfNull(arms);
        if (arms.LeanMu is not { Length: EngineConstants.ArmCount } || !arms.LeanMu.All(double.IsFinite)
            || arms.LeanVar is not { Length: EngineConstants.ArmCount } || !arms.LeanVar.All(v => v > 0 && double.IsFinite(v)))
        {
            arms.LeanMu = new double[EngineConstants.ArmCount];
            arms.LeanVar = Enumerable.Repeat(LeanMath.KidVar, EngineConstants.ArmCount).ToArray();
        }
        arms.Worlds &= LeanMath.WorldMaskAll;
    }

    private static double Round(double x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
}
