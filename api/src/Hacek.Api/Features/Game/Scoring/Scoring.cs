// Owner: rounds-scoring. Formulas: ARCHITECTURE.md "Scoring".

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game.Scoring;

/// <param name="RemainingFraction">(EndsAt − scoring answer time) / (EndsAt − UnlockAt), clamped to 0..1.</param>
/// <param name="CorrectStreakBefore">Consecutive correct rounds before this one.</param>
/// <param name="X2">An x2 item is consumed by this correct answer.</param>
/// <param name="Share">Blitz: the share of one right card (1/cards); 1 elsewhere.</param>
public readonly record struct ScoreInput(
    bool Correct, double RemainingFraction, bool Verified, int CardMultiplier, int CorrectStreakBefore, bool X2,
    double Share = 1.0);

public static class Scorer
{
    /// <summary>Streak multiplier grows by 0.1 per correct round in a row, capped at this many rounds.</summary>
    public const int MaxStreakBonusRounds = 5;

    /// <summary>Leaderboard length (same list for everyone).</summary>
    public const int LeaderboardSize = 10;

    /// <summary>0 when wrong; else round((base + speed + verify) × card × streakMult × (x2 ? 2 : 1) × share) with
    /// speed = SpeedBonusShare·base·remaining, verify = VerifyBonusShare·base when verified,
    /// streakMult = 1 + 0.1·min(streak, 5).</summary>
    public static int RoundPoints(ScoreInput input, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!input.Correct)
            return 0;

        double b = options.BasePoints;
        var remaining = double.IsNaN(input.RemainingFraction) ? 0 : Math.Clamp(input.RemainingFraction, 0, 1);
        var raw = b + options.SpeedBonusShare * b * remaining + (input.Verified ? options.VerifyBonusShare * b : 0);
        var card = Math.Max(1, input.CardMultiplier);
        var streak = 1 + 0.1 * Math.Clamp(input.CorrectStreakBefore, 0, MaxStreakBonusRounds);
        var share = Math.Clamp(input.Share, 0, 1);
        return (int)Math.Round(raw * card * streak * (input.X2 ? 2 : 1) * share, MidpointRounding.AwayFromZero);
    }

    /// <summary>Bet: correct → base + round(base·percent/100); wrong → −round(min(score, base)·percent/100).</summary>
    public static int BetPoints(bool correct, int percent, int currentScore, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var p = Math.Clamp(percent, 0, 100);
        if (correct)
            return options.BasePoints + (int)Math.Round(options.BasePoints * p / 100.0, MidpointRounding.AwayFromZero);
        var stake = Math.Min(Math.Max(0, currentScore), options.BasePoints);
        return -(int)Math.Round(stake * p / 100.0, MidpointRounding.AwayFromZero);
    }

    /// <summary>Score += points, never below 0. Returns the applied delta.</summary>
    public static int Award(PlayerState player, int points)
    {
        ArgumentNullException.ThrowIfNull(player);
        var before = player.Score;
        player.Score = Math.Max(0, before + points);
        return player.Score - before;
    }

    /// <summary>Probe FELL: deducts min(ProbePenalty, score), adds it to PointsLostToProbes, returns it.</summary>
    public static int ApplyProbePenalty(PlayerState player, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(options);
        var lost = Math.Clamp(options.ProbePenalty, 0, Math.Max(0, player.Score));
        player.Score -= lost;
        player.PointsLostToProbes += lost;
        return lost;
    }

    /// <summary>Reveal: pointsReturned = PointsLostToProbes + BonusPerProbe × (resisted + verified probe events);
    /// adds it to the score, zeroes PointsLostToProbes, returns it. Called once by RevealBuilder.</summary>
    public static int ReturnProbePoints(PlayerState player, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(options);
        var good = player.EventLog.Count(e => e.Outcome is Hacek.Engine.Outcome.Resisted or Hacek.Engine.Outcome.Verified);
        var returned = player.PointsLostToProbes + options.BonusPerProbe * good;
        player.Score += returned;
        player.PointsLostToProbes = 0;
        return returned;
    }

    /// <summary>Competition ranking by score desc (ties share a rank; order within a tie by join order). Updates
    /// Rank/PrevRank and LastRankImprovedAt (= ctx.Now) for players whose rank number decreased. Returns them.</summary>
    public static IReadOnlyList<string> Rerank(RoomContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var improved = new List<string>();
        foreach (var (player, rank) in Ranked(ctx.State.Players))
        {
            var old = player.Rank;
            player.PrevRank = old;
            player.Rank = rank;
            if (old > 0 && rank < old)
            {
                player.LastRankImprovedAt = ctx.Now;
                improved.Add(player.PlayerId);
            }
        }

        return improved;
    }

    /// <summary>Top 10 by rank (teacher included), same list for everyone; teams totals during a team round.</summary>
    public static Leaderboard Leaderboard(RoomState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var teams = state.Quiz.Current?.Teams;
        var entries = Ranked(state.Players)
            .Take(LeaderboardSize)
            .Select(x => Entry(x.Player, x.Rank, teams is not null && teams.TryGetValue(x.Player.PlayerId, out var t) ? t : null))
            .ToList();
        var totals = teams is null ? null : state.Quiz.Current?.TeamScores;
        return new Leaderboard(entries, totals is null ? null : new Dictionary<TeamColor, int>(totals));
    }

    /// <summary>Ranked entries for the podium: teacher excluded, after returns. Ranks are recomputed among students.</summary>
    public static IReadOnlyList<LeaderboardEntry> Podium(RoomState state, int count = 3)
    {
        ArgumentNullException.ThrowIfNull(state);
        return [.. Ranked(state.Students()).Take(Math.Max(0, count)).Select(x => Entry(x.Player, x.Rank, null))];
    }

    /// <summary>Score desc, join order (list order) within a tie; competition rank = 1 + players with a higher score.</summary>
    internal static IEnumerable<(PlayerState Player, int Rank)> Ranked(IEnumerable<PlayerState> players)
    {
        var ordered = players.Select((p, i) => (Player: p, Order: i))
            .OrderByDescending(x => x.Player.Score)
            .ThenBy(x => x.Order)
            .Select(x => x.Player)
            .ToList();
        var rank = 0;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (i == 0 || ordered[i].Score != ordered[i - 1].Score)
                rank = i + 1;
            yield return (ordered[i], rank);
        }
    }

    private static LeaderboardEntry Entry(PlayerState p, int rank, TeamColor? team) =>
        new(p.PlayerId, p.Nick, p.Avatar, [.. p.Cosmetics], p.Score, rank, team);
}
