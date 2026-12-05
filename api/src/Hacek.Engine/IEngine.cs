namespace Hacek.Engine;

/// <summary>
/// What the game uses. Implemented by <see cref="ManagedEngine"/> (pure C#) and, in build step 8, by the
/// native Rust library behind the same interface. All methods are pure functions of their inputs except
/// <see cref="Update"/> and <see cref="Pick"/>, which mutate the given <see cref="PlayerArms"/>.
/// Not thread-safe by design: a room actor calls it from its single loop.
/// </summary>
public interface IEngine
{
    /// <summary>e.g. "managed:thompson", "native:thompson".</summary>
    string Name { get; }

    /// <summary>α += w·s; β += w·(1−s); Events[arm]++ — or nothing when s is null (TIMEOUT).</summary>
    void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight);

    /// <summary>Class aggregates over the given players (teacher excluded by the caller).</summary>
    ClassStats Class(IReadOnlyCollection<PlayerArms> players);

    /// <summary>Samples θ for all arms once (from the player's arms, or the pooled class arms for ClassBandit),
    /// applies the policy, appends the pick to <see cref="PlayerArms.LastPicks"/> (trimmed to
    /// <see cref="EngineConstants.MaxSameArmInRow"/>) and returns it.</summary>
    Arm Pick(PlayerArms arms, ClassStats cls, IUniformSource rng);

    /// <summary>αEff/(αEff+βEff) with the class blend: estimated P(fall) for that arm.</summary>
    double PosteriorMean(PlayerArms arms, Arm arm, ClassStats cls);

    /// <summary>1 (easy) … 3 (hard) from p̄ = mean PosteriorMean over all arms
    /// (p̄ ≥ <see cref="EngineConfig.EasyAtOrAbove"/> → 1, p̄ &lt; <see cref="EngineConfig.HardBelow"/> → 3, else 2).</summary>
    int Level(PlayerArms arms, ClassStats cls);

    /// <summary>Update with the content level of the scenario played (1 obvious … 3 subtle; 0 = none, e.g. a probe).
    /// Engines that ignore content metadata use the plain update.</summary>
    void Update(PlayerArms arms, Arm arm, Outcome outcome, double weight, int level) => Update(arms, arm, outcome, weight);

    /// <summary>Content level (1..3) for the next round on <paramref name="arm"/>; default = <see cref="Level"/>.</summary>
    int LevelFor(PlayerArms arms, Arm arm, ClassStats cls) => Level(arms, cls);

    /// <summary>Called once per lesson at the reveal with the students' arms (teacher excluded). Engines that learn
    /// across lessons keep anonymous class aggregates only; default: nothing.</summary>
    void LessonEnded(IReadOnlyCollection<PlayerArms> students)
    {
    }

    /// <summary>argmax PosteriorMean over all arms (ties → lowest arm index); null unless that arm has
    /// Events ≥ <see cref="EngineConfig.MainTrickMinEvents"/>.</summary>
    Arm? MainArm(PlayerArms arms, ClassStats cls);
}
