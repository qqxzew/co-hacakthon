namespace Hacek.Engine;

/// <summary>Engine constants (tuned by the simulator in step 9). Defaults are the spec values.</summary>
public sealed record EngineConfig
{
    /// <summary>Initial α of every arm (engine-golden.json updates.start.alpha).</summary>
    public double PriorAlpha { get; init; } = 1.0;

    /// <summary>Initial β of every arm.</summary>
    public double PriorBeta { get; init; } = 1.0;

    /// <summary>Class-mean blend: αEff = α + PriorStrength·m, βEff = β + PriorStrength·(1 − m), where m is the
    /// class mean posterior for that arm (spec: α0 = 1 + 2m, β0 = 1 + 2(1 − m) with the flat 1/1 start).</summary>
    public double PriorStrength { get; init; } = 2.0;

    /// <summary>Level from the mean posterior P(fall) p̄ across arms: p̄ ≥ EasyAtOrAbove → 1.</summary>
    public double EasyAtOrAbove { get; init; } = 0.6;

    /// <summary>p̄ &lt; HardBelow → 3; otherwise 2.</summary>
    public double HardBelow { get; init; } = 0.4;

    /// <summary>MainTrick requires at least this many events on the arm.</summary>
    public int MainTrickMinEvents { get; init; } = 2;

    public static EngineConfig Default { get; } = new();
}
