namespace Hacek.Engine.Policies;

/// <summary>One Beta set per class, no per-child targeting: θ is sampled from <see cref="ClassStats.Pooled"/>
/// (<see cref="ThetaSource.Pooled"/>: the engine passes the pooled arms to the sampler) and the pick is argmax θ
/// among arms allowed for this player (3×-in-a-row rule only; no per-player warm-up).</summary>
public sealed class ClassBanditPolicy : IPolicy
{
    public string Name => "classBandit";

    public ThetaSource Theta => ThetaSource.Pooled;

    public int Pick(PlayerArms arms, ReadOnlySpan<double> theta, PickContext ctx)
    {
        Span<bool> allowed = stackalloc bool[EngineConstants.ArmCount];
        PickRules.Allowed(ctx.LastPicks ?? [], allowed);
        return PickRules.ArgmaxAllowed(theta, allowed);
    }
}
