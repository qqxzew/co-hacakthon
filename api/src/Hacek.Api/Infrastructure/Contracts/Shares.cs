namespace Hacek.Api.Infrastructure.Contracts;

/// <summary>
/// The only way to build a contract share (RevealCounter.Share, MainTrick.ClassShare,
/// ReportTrigger.Share, ReportAction.Share): class aggregates only (root CLAUDE.md rule 7).
/// </summary>
public static class Shares
{
    /// <summary>Below this many players no numbers are shown.</summary>
    public const int MinPlayers = 10;

    /// <returns><c>null</c> below <see cref="MinPlayers"/>; otherwise <paramref name="count"/>/<paramref name="players"/>
    /// rounded to 0.1 (10 %), half away from zero. Computed in decimal, so 3/10 is exactly 0.3 on the wire.</returns>
    public static double? Of(int count, int players)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, players);
        if (players < MinPlayers)
            return null;
        return (double)Math.Round((decimal)count / players, 1, MidpointRounding.AwayFromZero);
    }
}
