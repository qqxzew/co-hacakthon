namespace Hacek.Engine;

/// <summary>The class-mean blend shared by the sampler, the engine and the rule policy (never stored).</summary>
public static class ClassMath
{
    /// <summary>Class mean m of an arm nobody touched (and the fallback for a missing or NaN mean).</summary>
    public const double NeutralMean = 0.5;

    /// <summary>m for one arm, clamped to [0, 1]; <see cref="NeutralMean"/> when missing or NaN.</summary>
    public static double Mean(ClassStats? cls, int arm)
    {
        if (cls?.Mean is not { } means || arm < 0 || arm >= means.Count)
            return NeutralMean;
        var m = means[arm];
        return double.IsNaN(m) ? NeutralMean : Math.Clamp(m, 0.0, 1.0);
    }

    /// <summary>αEff = α + S·m, βEff = β + S·(1 − m) with S = <see cref="EngineConfig.PriorStrength"/>.</summary>
    public static (double Alpha, double Beta) Effective(PlayerArms arms, int arm, ClassStats? cls, EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(arms);
        ArgumentNullException.ThrowIfNull(config);
        var m = Mean(cls, arm);
        return (arms.Alpha[arm] + config.PriorStrength * m, arms.Beta[arm] + config.PriorStrength * (1.0 - m));
    }

    /// <summary>Throws when the per-arm arrays don't have <see cref="EngineConstants.ArmCount"/> entries
    /// (e.g. a corrupt snapshot).</summary>
    public static void EnsureShape(PlayerArms arms)
    {
        ArgumentNullException.ThrowIfNull(arms);
        if (arms.Alpha is not { Length: EngineConstants.ArmCount }
            || arms.Beta is not { Length: EngineConstants.ArmCount }
            || arms.Events is not { Length: EngineConstants.ArmCount }
            || arms.LastPicks is null)
            throw new ArgumentException($"PlayerArms must hold {EngineConstants.ArmCount} arms.", nameof(arms));
    }
}
