namespace Hacek.Engine;

/// <summary>
/// One Beta(α, β) per arm for one player (or the pooled class in <see cref="ClassStats"/>).
/// Plain mutable data so it serializes inside the API's RoomState snapshot (System.Text.Json, public
/// get/set, arrays of length <see cref="EngineConstants.ArmCount"/>). Holds evidence only: the class
/// prior blend is applied on read (<see cref="IEngine.PosteriorMean"/>), never stored.
/// </summary>
public sealed class PlayerArms
{
    /// <summary>α per arm; starts at <see cref="EngineConfig.PriorAlpha"/>.</summary>
    public double[] Alpha { get; set; } = Filled(1.0);

    /// <summary>β per arm; starts at <see cref="EngineConfig.PriorBeta"/>.</summary>
    public double[] Beta { get; set; } = Filled(1.0);

    /// <summary>Number of non-timeout updates per arm. Touched = Events &gt; 0. MainTrick needs ≥ 2.</summary>
    public int[] Events { get; set; } = new int[EngineConstants.ArmCount];

    /// <summary>Most recent picks, oldest first, at most <see cref="EngineConstants.MaxSameArmInRow"/> kept.
    /// Shared by personal-round picks and probe picks.</summary>
    public List<Arm> LastPicks { get; set; } = [];

    /// <summary>LEAN: mean of the player's learned deviation per arm (probit units; see Lean/LeanMath).</summary>
    public double[] LeanMu { get; set; } = new double[EngineConstants.ArmCount];

    /// <summary>LEAN: variance of that deviation per arm; starts at <see cref="Lean.LeanMath.KidVar"/>.</summary>
    public double[] LeanVar { get; set; } = Filled(Lean.LeanMath.KidVar);

    /// <summary>The worlds the player picked (bit w = <c>World</c> w, contract order); 0 = no preference.
    /// Content metadata for LEAN, set by SetWorlds.</summary>
    public int Worlds { get; set; }

    public bool IsTouched(Arm arm) => Events[(int)arm] > 0;

    public static PlayerArms Fresh(EngineConfig config) => new()
    {
        Alpha = Filled(config.PriorAlpha),
        Beta = Filled(config.PriorBeta),
    };

    private static double[] Filled(double value)
    {
        var a = new double[EngineConstants.ArmCount];
        Array.Fill(a, value);
        return a;
    }
}
