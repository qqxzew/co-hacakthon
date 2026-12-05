namespace Hacek.Engine;

/// <summary>Per-arm class aggregates, recomputed on demand by <see cref="IEngine.Class"/> (never stored).</summary>
/// <param name="Mean">m per arm: the mean posterior mean over players who touched that arm; 0.5 when nobody did.</param>
/// <param name="Pooled">Pooled evidence of the class (Σ(α−α0), Σ(β−β0) on top of the prior, Σ events) — the
/// single Beta set the ClassBandit policy samples from.</param>
/// <param name="Players">Number of players aggregated.</param>
public sealed record ClassStats(IReadOnlyList<double> Mean, PlayerArms Pooled, int Players)
{
    public static ClassStats Neutral(EngineConfig config) =>
        new(Enumerable.Repeat(0.5, EngineConstants.ArmCount).ToArray(), PlayerArms.Fresh(config), 0);
}
