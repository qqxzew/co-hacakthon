namespace Hacek.Engine.Lean;

/// <summary>
/// Frozen population prior of the LEAN model (spec: <c>engine/src/lean.rs</c>): per-arm baseline (probit units),
/// content-level effect (levels 1 obvious … 3 subtle) and world-pick affinity per (world, arm). Learned from anonymous
/// class aggregates of past lessons (<see cref="LeanPriorMath.Combine"/>), never from a single child.
/// </summary>
public sealed record LeanPrior
{
    public const int LevelCount = 3;
    /// <summary>Contract order: gaming, marketplace, social, family, easyMoney, sms.</summary>
    public const int WorldCount = 6;
    public const int FlatLength = EngineConstants.ArmCount + LevelCount + WorldCount * EngineConstants.ArmCount;

    /// <summary>Baseline probit per arm.</summary>
    public required double[] Theta { get; init; }

    /// <summary>Level effect for levels 1..3 (index 0..2).</summary>
    public required double[] Level { get; init; }

    /// <summary>World × arm affinity, world-major (index w·6 + arm).</summary>
    public required double[] WorldArm { get; init; }

    /// <summary>Number of past lessons behind this prior (0 = expert seed only).</summary>
    public int Lessons { get; init; }

    /// <summary>The seed before any lesson: every trick P(fall) ≈ 0.3, an obvious scenario −0.6 and a subtle one +0.5
    /// probit (expert assumption, the simulator's mild world), no world effect.</summary>
    public static LeanPrior Expert { get; } = new()
    {
        Theta = Enumerable.Repeat(-0.5244, EngineConstants.ArmCount).ToArray(),
        Level = [-0.6, 0.0, 0.5],
        WorldArm = new double[WorldCount * EngineConstants.ArmCount],
        Lessons = 0,
    };

    public double[] ToFlat()
    {
        var f = new double[FlatLength];
        Theta.CopyTo(f, 0);
        Level.CopyTo(f, EngineConstants.ArmCount);
        WorldArm.CopyTo(f, EngineConstants.ArmCount + LevelCount);
        return f;
    }

    public bool IsValid() =>
        Theta is { Length: EngineConstants.ArmCount } && Level is { Length: LevelCount }
        && WorldArm is { Length: WorldCount * EngineConstants.ArmCount }
        && Theta.Concat(Level).Concat(WorldArm).All(double.IsFinite) && Lessons >= 0;
}

/// <summary>
/// What one finished lesson contributes to the prior: class means only, each from ≥ <see cref="MinGroup"/> players
/// (null where fewer), rounded to 2 decimals; the player count rounded to 10. No ids, no per-child values.
/// </summary>
public sealed record LeanLessonAggregate
{
    /// <summary>Hard rule 7: aggregates need ≥ 10 players.</summary>
    public const int MinGroup = 10;

    /// <summary>Estimated class baseline per arm (null = fewer than 10 players touched the arm).</summary>
    public required double?[] Theta { get; init; }

    /// <summary>Estimated world × arm affinity, world-major (null = fewer than 10 players picked that world).</summary>
    public required double?[] WorldArm { get; init; }

    /// <summary>Students in the lesson, rounded to 10.</summary>
    public int Players { get; init; }
}

/// <summary>Where the LEAN engine reads its prior and reports a finished lesson.</summary>
public interface ILeanPriorSource
{
    LeanPrior Current { get; }

    /// <summary>Called once per lesson (at the reveal) with the class aggregate. Must not block.</summary>
    void Record(LeanLessonAggregate lesson);
}

/// <summary>In-memory prior source (tests, no database): expert seed plus the lessons recorded in this process.</summary>
public sealed class InMemoryLeanPriorSource(LeanPrior? seed = null) : ILeanPriorSource
{
    private readonly LeanPrior _seed = seed ?? LeanPrior.Expert;
    private readonly List<LeanLessonAggregate> _lessons = [];
    private readonly Lock _gate = new();
    private LeanPrior? _current;

    public LeanPrior Current
    {
        get
        {
            lock (_gate)
                return _current ??= LeanPriorMath.Combine(_seed, _lessons);
        }
    }

    public IReadOnlyList<LeanLessonAggregate> Lessons
    {
        get
        {
            lock (_gate)
                return [.. _lessons];
        }
    }

    public void Record(LeanLessonAggregate lesson)
    {
        ArgumentNullException.ThrowIfNull(lesson);
        lock (_gate)
        {
            _lessons.Add(lesson);
            _current = null;
        }
    }
}

public static class LeanPriorMath
{
    /// <summary>The expert seed counts as this many lessons in the running mean.</summary>
    public const double SeedWeight = 3.0;

    /// <summary>Prior = per-entry mean of the seed (weight <see cref="SeedWeight"/>) and every lesson that has a value
    /// for that entry (weight 1). Levels stay the seed's (not learned from lessons yet).</summary>
    public static LeanPrior Combine(LeanPrior seed, IReadOnlyCollection<LeanLessonAggregate> lessons)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(lessons);
        var valid = lessons.Where(l => l.Theta is { Length: EngineConstants.ArmCount }
                                       && l.WorldArm is { Length: LeanPrior.WorldCount * EngineConstants.ArmCount }).ToList();
        return seed with
        {
            Theta = Blend(seed.Theta, valid.Select(l => l.Theta)),
            WorldArm = Blend(seed.WorldArm, valid.Select(l => l.WorldArm)),
            Level = [.. seed.Level],
            Lessons = valid.Count,
        };
    }

    private static double[] Blend(double[] seed, IEnumerable<double?[]> rows)
    {
        var sum = seed.Select(x => x * SeedWeight).ToArray();
        var weight = Enumerable.Repeat(SeedWeight, seed.Length).ToArray();
        foreach (var row in rows)
        {
            for (var i = 0; i < seed.Length; i++)
            {
                if (row[i] is { } v && double.IsFinite(v))
                {
                    sum[i] += v;
                    weight[i] += 1;
                }
            }
        }
        return [.. sum.Select((s, i) => s / weight[i])];
    }
}
