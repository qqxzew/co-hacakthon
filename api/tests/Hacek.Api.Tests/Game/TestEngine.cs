using Hacek.Engine;

namespace Hacek.Api.Tests.Game;

/// <summary>A predictable IEngine for slice tests that must not depend on the managed engine: Update applies the
/// spec rule, Pick returns <see cref="NextPick"/> (or the arms round-robin), Level returns <see cref="FixedLevel"/>.</summary>
public sealed class TestEngine : IEngine
{
    private int _roundRobin;

    public Arm? NextPick { get; set; }
    public int FixedLevel { get; set; } = 2;
    public List<(Arm Arm, Outcome Outcome, double Weight)> Updates { get; } = [];

    public string Name => "test";

    public void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight)
    {
        Updates.Add((arm, outcome, weight));
        if (EngineConstants.Value(outcome) is not { } s)
            return;
        arms.Alpha[(int)arm] += weight * s;
        arms.Beta[(int)arm] += weight * (1 - s);
        arms.Events[(int)arm]++;
    }

    public ClassStats Class(IReadOnlyCollection<PlayerArms> players) => ClassStats.Neutral(EngineConfig.Default);

    public Arm Pick(PlayerArms arms, ClassStats cls, IUniformSource rng)
    {
        var arm = NextPick ?? (Arm)(_roundRobin++ % EngineConstants.ArmCount);
        arms.LastPicks.Add(arm);
        if (arms.LastPicks.Count > EngineConstants.MaxSameArmInRow)
            arms.LastPicks.RemoveAt(0);
        return arm;
    }

    public double PosteriorMean(PlayerArms arms, Arm arm, ClassStats cls) =>
        arms.Alpha[(int)arm] / (arms.Alpha[(int)arm] + arms.Beta[(int)arm]);

    public int Level(PlayerArms arms, ClassStats cls) => FixedLevel;

    public Arm? MainArm(PlayerArms arms, ClassStats cls)
    {
        var best = Arm.Urgency;
        foreach (var arm in Enum.GetValues<Arm>())
            if (PosteriorMean(arms, arm, cls) > PosteriorMean(arms, best, cls))
                best = arm;
        return arms.Events[(int)best] >= 2 ? best : null;
    }
}
