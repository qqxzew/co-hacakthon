namespace Hacek.Engine;

/// <summary>Everything a policy may look at besides the arms and θ. Discrete data only.</summary>
/// <param name="LastPicks">Most recent picks, oldest first (engine-golden.json <c>lastPicks</c>).</param>
/// <param name="Class">Class aggregates (ClassBandit, Rule); may be null in golden tests.</param>
public readonly record struct PickContext(IReadOnlyList<Arm> LastPicks, ClassStats? Class = null);

/// <summary>Which arms the engine samples θ from before calling <see cref="IPolicy.Pick"/>.</summary>
public enum ThetaSource
{
    /// <summary>θ_k ~ Beta of the player's own arms (with the class blend).</summary>
    Player,

    /// <summary>θ_k ~ Beta of the pooled class arms (<see cref="ClassStats.Pooled"/>, with the class blend).</summary>
    Pooled,

    /// <summary>The policy ignores θ; the engine passes zeros and does not touch the random source.</summary>
    None,
}

/// <summary>
/// Picks one arm. Sampling is separate (<see cref="IThetaSampler"/>), so a policy is a pure function of its
/// inputs and engine-golden.json can test it with a given θ.
/// Thompson rule: (1) warm-up: the first untouched <b>allowed</b> arm in arm order; (2) else argmax θ among allowed
/// arms; allowed = not the arm that fills <see cref="PickContext.LastPicks"/> <see cref="EngineConstants.MaxSameArmInRow"/>×
/// in a row (so the no-3× rule holds even when an arm was picked twice and both events timed out).
/// Ties and NaN → lowest arm index. Same rules as the Rust crate (<c>engine/src/lib.rs</c>).
/// </summary>
public interface IPolicy
{
    /// <summary>Config value of Engine:Policy: "thompson", "rule" or "classBandit".</summary>
    string Name { get; }

    /// <summary>Which arms the engine samples θ from for this policy.</summary>
    ThetaSource Theta { get; }

    /// <param name="arms">The player's arms (touched flags come from <see cref="PlayerArms.Events"/>).</param>
    /// <param name="theta">One sample per arm, length <see cref="EngineConstants.ArmCount"/>, sampled for ALL arms.</param>
    /// <returns>The arm index (cast to <see cref="Arm"/>).</returns>
    int Pick(PlayerArms arms, ReadOnlySpan<double> theta, PickContext ctx);
}
