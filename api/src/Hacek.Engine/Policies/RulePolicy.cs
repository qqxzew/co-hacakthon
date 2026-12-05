namespace Hacek.Engine.Policies;

/// <summary>
/// Human-defined, explainable tree (AI-Act fallback). Ignores θ (<see cref="ThetaSource.None"/>: the random source is
/// not touched), so it is fully deterministic:
/// <list type="number">
/// <item>an untouched arm → test it (first untouched allowed arm in arm order);</item>
/// <item>else the allowed arm with the highest observed fall rate so far, weighted by event weight:
/// (α−α0) / ((α−α0) + (β−β0)) = Σw·s / Σw, with α0/β0 = the start values (<see cref="EngineConfig.PriorAlpha"/>,
/// <see cref="EngineConfig.PriorBeta"/>), 0 without evidence;</item>
/// <item>ties → higher class mean (<see cref="PickContext.Class"/>, 0.5 when absent) → lower arm index;</item>
/// <item>never the same arm 3× in a row.</item>
/// </list>
/// The default policy (Engine:Policy = rule): beats Thompson at the game's 13-event horizon in the simulator.
/// Same tree as the Rust crate's rule policy (<c>engine/src/lib.rs</c> <c>rule_pick</c>, FFI <c>hacek_rule_pick</c>;
/// <c>rule_scores</c> there is only an approximate score view).
/// </summary>
public sealed class RulePolicy(EngineConfig config) : IPolicy
{
    private readonly EngineConfig _config = config ?? throw new ArgumentNullException(nameof(config));

    public RulePolicy() : this(EngineConfig.Default)
    {
    }

    public string Name => "rule";

    public ThetaSource Theta => ThetaSource.None;

    public int Pick(PlayerArms arms, ReadOnlySpan<double> theta, PickContext ctx)
    {
        ArgumentNullException.ThrowIfNull(arms);
        Span<bool> allowed = stackalloc bool[EngineConstants.ArmCount];
        PickRules.Allowed(ctx.LastPicks ?? [], allowed);
        if (PickRules.WarmUp(arms, allowed) is { } warm)
            return warm;

        var best = -1;
        var bestRate = double.NegativeInfinity;
        var bestMean = double.NegativeInfinity;
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            if (!allowed[i])
                continue;
            var rate = FallRate(arms, i);
            var mean = ctx.Class is { } cls ? ClassMath.Mean(cls, i) : ClassMath.NeutralMean;
            if (best < 0 || rate > bestRate || (rate == bestRate && mean > bestMean))
            {
                best = i;
                bestRate = rate;
                bestMean = mean;
            }
        }
        return best;
    }

    /// <summary>Observed weighted fall rate Σw·s / Σw of one arm; 0 when the arm has no evidence.</summary>
    public double FallRate(PlayerArms arms, int arm)
    {
        ArgumentNullException.ThrowIfNull(arms);
        var fell = arms.Alpha[arm] - _config.PriorAlpha;
        var total = fell + (arms.Beta[arm] - _config.PriorBeta);
        var rate = total > 0 ? fell / total : 0.0;
        return double.IsNaN(rate) ? 0.0 : rate;
    }
}
