namespace Hacek.Engine.Policies;

/// <summary>Thompson policy (not the default; see RulePolicy): warm-up (first untouched allowed arm), else argmax θ among allowed arms
/// (see <see cref="IPolicy"/>). θ comes from the player's own arms with the class blend.
/// Must pass engine-golden.json picks.</summary>
public sealed class ThompsonPolicy : IPolicy
{
    public string Name => "thompson";

    public ThetaSource Theta => ThetaSource.Player;

    public int Pick(PlayerArms arms, ReadOnlySpan<double> theta, PickContext ctx)
    {
        ArgumentNullException.ThrowIfNull(arms);
        Span<bool> allowed = stackalloc bool[EngineConstants.ArmCount];
        PickRules.Allowed(ctx.LastPicks ?? [], allowed);
        return PickRules.WarmUp(arms, allowed) ?? PickRules.ArgmaxAllowed(theta, allowed);
    }
}
