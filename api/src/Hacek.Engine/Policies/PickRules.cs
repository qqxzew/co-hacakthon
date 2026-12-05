namespace Hacek.Engine.Policies;

/// <summary>Building blocks shared by the policies (mirror of <c>allowed</c>, <c>warmup_arm</c> and
/// <c>argmax_allowed</c> in <c>engine/src/lib.rs</c>). Pure functions over discrete inputs.</summary>
public static class PickRules
{
    /// <summary>Fills <paramref name="allowed"/> (length <see cref="EngineConstants.ArmCount"/>): every arm is allowed
    /// except the one that filled the last <see cref="EngineConstants.MaxSameArmInRow"/> picks (no 3× in a row).
    /// Only the tail of <paramref name="lastPicks"/> (oldest first) matters; unknown arm values are ignored.</summary>
    public static void Allowed(IReadOnlyList<Arm> lastPicks, Span<bool> allowed)
    {
        ArgumentNullException.ThrowIfNull(lastPicks);
        if (allowed.Length != EngineConstants.ArmCount)
            throw new ArgumentException($"Expected {EngineConstants.ArmCount} entries.", nameof(allowed));

        allowed.Fill(true);
        var n = lastPicks.Count;
        if (n < EngineConstants.MaxSameArmInRow)
            return;

        var last = lastPicks[n - 1];
        for (var k = n - EngineConstants.MaxSameArmInRow; k < n - 1; k++)
        {
            if (lastPicks[k] != last)
                return;
        }

        var index = (int)last;
        if (index >= 0 && index < EngineConstants.ArmCount)
            allowed[index] = false;
    }

    /// <summary>The first untouched allowed arm in arm order, or null when every allowed arm has evidence.</summary>
    public static int? WarmUp(PlayerArms arms, ReadOnlySpan<bool> allowed)
    {
        ArgumentNullException.ThrowIfNull(arms);
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            if (allowed[i] && arms.Events[i] <= 0)
                return i;
        }
        return null;
    }

    /// <summary>Argmax of <paramref name="scores"/> among allowed arms; ties and NaN resolve to the lowest index.
    /// At most one arm is ever disallowed, so a result always exists.</summary>
    public static int ArgmaxAllowed(ReadOnlySpan<double> scores, ReadOnlySpan<bool> allowed)
    {
        if (scores.Length != EngineConstants.ArmCount)
            throw new ArgumentException($"Expected {EngineConstants.ArmCount} entries.", nameof(scores));

        var best = -1;
        var bestValue = double.NegativeInfinity;
        for (var i = 0; i < EngineConstants.ArmCount; i++)
        {
            if (!allowed[i])
                continue;
            var v = double.IsNaN(scores[i]) ? double.NegativeInfinity : scores[i];
            if (best < 0 || v > bestValue)
            {
                best = i;
                bestValue = v;
            }
        }

        return best >= 0 ? best : throw new InvalidOperationException("No arm is allowed.");
    }
}
