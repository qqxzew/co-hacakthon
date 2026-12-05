namespace Hacek.Engine;

/// <summary>The six arms, in contract order (realtime.ts <c>Trigger</c>, engine-golden.json <c>armOrder</c>).
/// <c>(int)arm</c> is the index into every per-arm array. The API maps <c>Trigger</c> ↔ <c>Arm</c> by cast;
/// a test asserts both enums have the same names in the same order.</summary>
public enum Arm { Urgency, Reward, Authority, LossFear, Friend, Crowd }

/// <summary>Discrete outcome of one event. The engine never sees timing or coordinates (root CLAUDE.md rule 5).</summary>
public enum Outcome { Fell, Partial, Resisted, Verified, Timeout }

public static class EngineConstants
{
    public const int ArmCount = 6;

    /// <summary>Weight of a probe outcome.</summary>
    public const double ProbeWeight = 1.0;

    /// <summary>Weight of a quiz answer outcome.</summary>
    public const double QuizWeight = 0.5;

    /// <summary>"Allowed = not the same arm 3× in a row": an arm picked this many times in a row is excluded.</summary>
    public const int MaxSameArmInRow = 2;

    /// <summary>Outcome value s: FELL 1.0 · PARTIAL 0.5 · RESISTED 0.0 · VERIFIED 0.0 · TIMEOUT → no update (null).</summary>
    public static double? Value(Outcome outcome) => outcome switch
    {
        Outcome.Fell => 1.0,
        Outcome.Partial => 0.5,
        Outcome.Resisted => 0.0,
        Outcome.Verified => 0.0,
        Outcome.Timeout => null,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
