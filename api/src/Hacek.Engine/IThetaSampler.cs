namespace Hacek.Engine;

/// <summary>A uniform [0, 1) source. The API's seeded per-room RNG implements it, so picks are reproducible.</summary>
public interface IUniformSource
{
    double NextDouble();
}

/// <summary>Samples θ_k ~ Beta(αEff_k, βEff_k) for all arms at once (class-mean blend applied, see
/// <see cref="EngineConfig.PriorStrength"/>). Deterministic for a given uniform sequence.</summary>
public interface IThetaSampler
{
    /// <param name="arms">The arms to sample (the player's, or <see cref="ClassStats.Pooled"/> for ClassBandit).</param>
    /// <param name="theta">Output, length <see cref="EngineConstants.ArmCount"/>.</param>
    void Sample(PlayerArms arms, ClassStats cls, IUniformSource rng, Span<double> theta);
}

/// <summary>
/// Beta via two Gamma draws: Beta(a, b) = X / (X + Y), X ~ Gamma(a), Y ~ Gamma(b).
/// Gamma(shape ≥ 1): Marsaglia–Tsang (2000) squeeze/rejection with a Box–Muller normal (one normal per call, no
/// cached spare, so all state lives in the caller's uniform source). Gamma(shape &lt; 1): Gamma(shape + 1)·U^(1/shape).
/// Same algorithm as the Rust crate (<c>engine/src/rng.rs</c>); the uniform streams differ, so draws don't.
/// </summary>
public sealed class BetaThetaSampler : IThetaSampler
{
    /// <summary>Upper bound on rejection rounds. Acceptance is ≥ 95 % per round for shape ≥ 1, so this is only
    /// reached with a broken uniform source; the draw then falls back to the mode-ish value d.</summary>
    private const int MaxRejections = 1000;

    private readonly EngineConfig _config;

    public BetaThetaSampler(EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
    }

    public void Sample(PlayerArms arms, ClassStats cls, IUniformSource rng, Span<double> theta)
    {
        ClassMath.EnsureShape(arms);
        ArgumentNullException.ThrowIfNull(rng);
        if (theta.Length != EngineConstants.ArmCount)
            throw new ArgumentException($"Expected {EngineConstants.ArmCount} entries.", nameof(theta));

        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            var (a, b) = ClassMath.Effective(arms, i, cls, _config);
            theta[i] = Beta(a, b, rng);
        }
    }

    /// <summary>One Beta(a, b) draw in [0, 1]. Invalid parameters (≤ 0, NaN, ∞) degrade to 0.5 instead of throwing,
    /// so a corrupt snapshot can't stop a lesson.</summary>
    public static double Beta(double a, double b, IUniformSource rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var x = Gamma(a, rng);
        var y = Gamma(b, rng);
        var sum = x + y;
        return sum > 0 && double.IsFinite(sum) ? x / sum : 0.5;
    }

    /// <summary>One Gamma(shape, 1) draw; 0 for an invalid shape.</summary>
    public static double Gamma(double shape, IUniformSource rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (!(shape > 0) || !double.IsFinite(shape))
            return 0.0;

        if (shape < 1.0)
        {
            var u = OpenUniform(rng);
            return Gamma(shape + 1.0, rng) * Math.Pow(u, 1.0 / shape);
        }

        var d = shape - 1.0 / 3.0;
        var c = 1.0 / Math.Sqrt(9.0 * d);
        for (var round = 0; round < MaxRejections; round++)
        {
            var x = Normal(rng);
            var v = 1.0 + c * x;
            if (v <= 0)
                continue;
            v = v * v * v;
            var u = OpenUniform(rng);
            var x2 = x * x;
            if (u < 1.0 - 0.0331 * x2 * x2)
                return d * v;
            if (Math.Log(u) < 0.5 * x2 + d * (1.0 - v + Math.Log(v)))
                return d * v;
        }
        return d;
    }

    /// <summary>Standard normal via Box–Muller (cosine branch only).</summary>
    public static double Normal(IUniformSource rng)
    {
        var u1 = OpenUniform(rng);
        var u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    /// <summary>Uniform in (0, 1]: safe for log and pow.</summary>
    private static double OpenUniform(IUniformSource rng)
    {
        var u = 1.0 - rng.NextDouble();
        if (double.IsNaN(u) || u <= 0)
            return double.Epsilon;
        return u > 1.0 ? 1.0 : u;
    }
}
