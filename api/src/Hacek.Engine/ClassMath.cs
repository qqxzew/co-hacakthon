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

    /// <summary>Pooled class evidence (<see cref="ClassStats.Pooled"/>): the start values plus Σ(α−α0), Σ(β−β0) and
    /// Σ events over the players, each arm floored at the start values so it stays a valid Beta even for corrupt
    /// (below-start) inputs. Shared by the managed and the native engine.</summary>
    public static PlayerArms Pool(IReadOnlyCollection<PlayerArms> players, EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(config);
        var pooled = PlayerArms.Fresh(config);
        foreach (var p in players)
        {
            EnsureShape(p);
            for (var i = 0; i < EngineConstants.ArmCount; i++)
            {
                pooled.Alpha[i] += p.Alpha[i] - config.PriorAlpha;
                pooled.Beta[i] += p.Beta[i] - config.PriorBeta;
                pooled.Events[i] += Math.Max(0, p.Events[i]);
            }
        }

        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            pooled.Alpha[i] = Math.Max(pooled.Alpha[i], config.PriorAlpha);
            pooled.Beta[i] = Math.Max(pooled.Beta[i], config.PriorBeta);
        }
        return pooled;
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
