namespace Hacek.Engine.Lean;

/// <summary>
/// Managed mirror of <c>engine/src/lean.rs</c> (same constants, same arithmetic; parity tests compare both).
/// P(fall | kid, arm) = Φ(offset + μ[arm]); only the kid's deviation μ ~ N(mu, var) is learned, by closed-form
/// ADF steps on discrete outcomes.
/// </summary>
public static class LeanMath
{
    public const double KidVar = 0.6;
    public const double MinVar = 1e-3;
    public const double SharedVar = 0.05;
    public const double TargetFall = 0.6;
    public const int WorldMaskAll = (1 << LeanPrior.WorldCount) - 1;

    /// <summary>Numerical Recipes erfcc: fractional error &lt; 1.2e-7 everywhere.</summary>
    public static double Erfc(double x)
    {
        var z = Math.Abs(x);
        var t = 1.0 / (1.0 + 0.5 * z);
        var r = t * Math.Exp(-z * z - 1.26551223
            + t * (1.00002368 + t * (0.37409196 + t * (0.09678418 + t * (-0.18628806
            + t * (0.27886807 + t * (-1.13520398 + t * (1.48851587 + t * (-0.82215223 + t * 0.17087277)))))))));
        return x >= 0 ? r : 2.0 - r;
    }

    public static double Cdf(double x) => 0.5 * Erfc(-x / Math.Sqrt(2.0));

    public static double Pdf(double x) => Math.Exp(-0.5 * x * x) / Math.Sqrt(2.0 * Math.PI);

    /// <summary>Population part for <paramref name="arm"/>: baseline + level effect (1..3; 0 = none) + mean world affinity
    /// over the picked worlds (bits ≥ 6 ignored).</summary>
    public static double Offset(LeanPrior prior, int arm, int level, int worlds)
    {
        var o = prior.Theta[arm];
        if (level is >= 1 and <= LeanPrior.LevelCount)
            o += prior.Level[level - 1];
        var picked = worlds & WorldMaskAll;
        var n = System.Numerics.BitOperations.PopCount((uint)picked);
        if (n > 0)
        {
            var s = 0.0;
            for (var w = 0; w < LeanPrior.WorldCount; w++)
            {
                if ((picked & (1 << w)) != 0)
                    s += prior.WorldArm[w * EngineConstants.ArmCount + arm];
            }
            o += s / n;
        }
        return o;
    }

    private static void AdfStep(ref double mu, ref double var, double offset, double y, double omega)
    {
        var s2 = 1.0 + var;
        var sd = Math.Sqrt(s2);
        var t = y * (offset + mu) / sd;
        var v = Pdf(t) / Math.Max(Cdf(t), 1e-300);
        var w = v * (v + t);
        var vv = var;
        mu += omega * y * vv / sd * v;
        var = Math.Max(vv * (1.0 - omega * vv / s2 * w), MinVar);
    }

    /// <summary>Update arm with outcome value s and weight w ("fell" step ω = w·s, "resisted" step ω = w·(1−s)).
    /// TIMEOUT or an invalid weight → false, nothing changes.</summary>
    public static bool Update(double[] mu, double[] var, LeanPrior prior, int arm, int level, int worlds, Outcome outcome, double weight)
    {
        if (EngineConstants.Value(outcome) is not { } s || !(weight >= 0) || !double.IsFinite(weight))
            return false;
        var off = Offset(prior, arm, level, worlds);
        if (s > 0)
            AdfStep(ref mu[arm], ref var[arm], off, 1.0, weight * s);
        if (s < 1)
            AdfStep(ref mu[arm], ref var[arm], off, -1.0, weight * (1.0 - s));
        return true;
    }

    public static double Mean(double[] mu, double[] var, LeanPrior prior, int arm, int level, int worlds)
    {
        var m = Offset(prior, arm, level, worlds) + mu[arm];
        var v = var[arm] + SharedVar;
        return Cdf(m / Math.Sqrt(1.0 + v));
    }

    public static void Means(double[] mu, double[] var, LeanPrior prior, int worlds, Span<double> output)
    {
        for (var a = 0; a < EngineConstants.ArmCount; a++)
            output[a] = Mean(mu, var, prior, a, 0, worlds);
    }

    /// <summary>Warm-up (first untouched allowed arm), else the allowed arm with the highest mean; ties/NaN → earliest.</summary>
    public static int Pick(double[] mu, double[] var, LeanPrior prior, int worlds, ReadOnlySpan<bool> touched, IReadOnlyList<Arm> lastPicks)
    {
        Span<bool> ok = stackalloc bool[EngineConstants.ArmCount];
        Allowed(lastPicks, ok);
        for (var a = 0; a < EngineConstants.ArmCount; a++)
        {
            if (!touched[a] && ok[a])
                return a;
        }

        Span<double> m = stackalloc double[EngineConstants.ArmCount];
        Means(mu, var, prior, worlds, m);
        var best = -1;
        var bestV = double.NegativeInfinity;
        for (var a = 0; a < EngineConstants.ArmCount; a++)
        {
            if (!ok[a])
                continue;
            var v = double.IsNaN(m[a]) ? double.NegativeInfinity : m[a];
            if (best < 0 || v > bestV)
            {
                best = a;
                bestV = v;
            }
        }
        return best;
    }

    /// <summary>Level 1..3 whose predicted P(fall) is closest to <see cref="TargetFall"/>; ties → 2, then lower.</summary>
    public static int LevelFor(double[] mu, double[] var, LeanPrior prior, int arm, int worlds)
    {
        var best = 2;
        var bestD = double.PositiveInfinity;
        foreach (var l in (ReadOnlySpan<int>)[2, 1, 3])
        {
            var d = Math.Abs(Mean(mu, var, prior, arm, l, worlds) - TargetFall);
            if (d < bestD)
            {
                best = l;
                bestD = d;
            }
        }
        return best;
    }

    /// <summary>Not the arm of the last two picks if they are equal (same rule as the Beta policies).</summary>
    private static void Allowed(IReadOnlyList<Arm> lastPicks, Span<bool> ok)
    {
        ok.Fill(true);
        var n = lastPicks.Count;
        if (n >= EngineConstants.MaxSameArmInRow)
        {
            var a = lastPicks[n - EngineConstants.MaxSameArmInRow];
            var same = true;
            for (var i = n - EngineConstants.MaxSameArmInRow; i < n; i++)
                same &= lastPicks[i] == a;
            if (same && (int)a is >= 0 and < EngineConstants.ArmCount)
                ok[(int)a] = false;
        }
    }
}
