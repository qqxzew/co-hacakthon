using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Scoring;

public class ScorerTests
{
    private static readonly GameOptions O = new();

    private static int Points(bool correct = true, double remaining = 0, bool verified = false, int card = 1, int streak = 0, bool x2 = false) =>
        Scorer.RoundPoints(new ScoreInput(correct, remaining, verified, card, streak, x2), O);

    [Fact]
    public void Wrong_scores_nothing()
    {
        Assert.Equal(0, Points(correct: false, remaining: 1, verified: true, card: 2, streak: 5, x2: true));
    }

    [Fact]
    public void Base_plus_speed_bonus_capped_at_30_percent()
    {
        Assert.Equal(1000, Points(remaining: 0));
        Assert.Equal(1150, Points(remaining: 0.5));
        Assert.Equal(1300, Points(remaining: 1));
        Assert.Equal(1300, Points(remaining: 7));      // clamped
        Assert.Equal(1000, Points(remaining: -1));
    }

    [Fact]
    public void Verify_bonus_always_beats_the_max_speed_bonus()
    {
        var slowestVerified = Points(remaining: 0, verified: true);
        var fastestUnverified = Points(remaining: 1);
        Assert.Equal(1500, slowestVerified);
        Assert.True(slowestVerified > fastestUnverified);
        Assert.True(O.VerifyBonusShare > O.SpeedBonusShare);
    }

    [Fact]
    public void Card_streak_and_x2_multiply()
    {
        Assert.Equal(2000, Points(card: 2));
        Assert.Equal(1300, Points(streak: 3));
        Assert.Equal(1500, Points(streak: 5));
        Assert.Equal(1500, Points(streak: 50));        // capped at 5
        Assert.Equal(2000, Points(x2: true));
        Assert.Equal((int)Math.Round(1300 * 2 * 1.2 * 2.0), Points(remaining: 1, card: 2, streak: 2, x2: true));
    }

    [Fact]
    public void Blitz_share_scales_one_card()
    {
        var third = Scorer.RoundPoints(new ScoreInput(true, 0, false, 1, 0, false, 1.0 / 3), O);
        Assert.Equal(333, third);
    }

    [Theory]
    [InlineData(true, 70, 5000, 1700)]
    [InlineData(true, 0, 5000, 1000)]
    [InlineData(true, 100, 0, 2000)]
    [InlineData(false, 70, 5000, -700)]
    [InlineData(false, 50, 400, -200)]
    [InlineData(false, 100, 0, 0)]
    public void Bet_math(bool correct, int percent, int score, int expected)
    {
        Assert.Equal(expected, Scorer.BetPoints(correct, percent, score, O));
    }

    [Fact]
    public void Award_never_goes_below_zero()
    {
        var p = new PlayerState { Score = 300 };
        Assert.Equal(-300, Scorer.Award(p, -1000));
        Assert.Equal(0, p.Score);
        Assert.Equal(500, Scorer.Award(p, 500));
        Assert.Equal(500, p.Score);
    }

    [Fact]
    public void Probe_penalty_is_tracked_and_returned_with_a_bonus()
    {
        var p = new PlayerState { Score = 1000 };
        Assert.Equal(300, Scorer.ApplyProbePenalty(p, O));
        Assert.Equal(700, p.Score);
        p.Score = 100;
        Assert.Equal(100, Scorer.ApplyProbePenalty(p, O));
        Assert.Equal(0, p.Score);
        Assert.Equal(400, p.PointsLostToProbes);

        p.EventLog.Add(new ProbeEvent { Outcome = Outcome.Fell });
        p.EventLog.Add(new ProbeEvent { Outcome = Outcome.Resisted });
        p.EventLog.Add(new ProbeEvent { Outcome = Outcome.Verified });
        p.EventLog.Add(new ProbeEvent { Outcome = Outcome.Timeout });
        Assert.Equal(400 + 2 * 200, Scorer.ReturnProbePoints(p, O));
        Assert.Equal(800, p.Score);
        Assert.Equal(0, p.PointsLostToProbes);
    }

    [Fact]
    public void Rerank_uses_competition_ranking_and_join_order_in_ties()
    {
        var state = TestKit.NewState(5);
        int[] scores = [500, 900, 500, 1200, 100];
        for (var i = 0; i < 5; i++)
            state.Players[i].Score = scores[i];
        var ctx = TestKit.Context(state);

        var improved = Scorer.Rerank(ctx);
        Assert.Empty(improved);     // first ranking: nobody "improved"
        Assert.Equal(new[] { 3, 2, 3, 1, 5 }, state.Players.Select(p => p.Rank));

        var lb = Scorer.Leaderboard(state);
        Assert.Equal(new[] { "p4", "p2", "p1", "p3", "p5" }, lb.Entries.Select(e => e.PlayerId));
        Assert.Equal(new[] { 1, 2, 3, 3, 5 }, lb.Entries.Select(e => e.Rank));
        Assert.Null(lb.Teams);
    }

    [Fact]
    public void Rerank_marks_players_whose_rank_improved()
    {
        var state = TestKit.NewState(3);
        state.Players[0].Score = 300;
        state.Players[1].Score = 200;
        state.Players[2].Score = 100;
        Scorer.Rerank(TestKit.Context(state));

        state.Players[2].Score = 1000;
        var later = TestKit.LessonStart.AddMinutes(3);
        var improved = Scorer.Rerank(TestKit.Context(state, later));
        Assert.Equal(["p3"], improved);
        var p3 = state.Players[2];
        Assert.Equal(1, p3.Rank);
        Assert.Equal(3, p3.PrevRank);
        Assert.Equal(later, p3.LastRankImprovedAt);
        Assert.Null(state.Players[0].LastRankImprovedAt);
        Assert.Equal(2, state.Players[0].Rank);
    }

    [Fact]
    public void Leaderboard_is_top_10_with_the_teacher()
    {
        var state = TestKit.NewState(12, teacher: true);
        for (var i = 0; i < 12; i++)
            state.Players[i].Score = i * 100;
        var lb = Scorer.Leaderboard(state);
        Assert.Equal(10, lb.Entries.Count);
        Assert.Equal("p12", lb.Entries[0].PlayerId);   // the teacher leads
        Assert.Equal(Enumerable.Range(1, 10), lb.Entries.Select(e => e.Rank));
        Assert.All(lb.Entries, e => Assert.Null(e.Team));
    }

    [Fact]
    public void Leaderboard_carries_teams_after_a_team_round()
    {
        var state = TestKit.NewState(4);
        state.Quiz.Current = new RoundState
        {
            Kind = RoundKind.Team,
            Teams = new() { ["p1"] = TeamColor.Red, ["p2"] = TeamColor.Blue, ["p3"] = TeamColor.Red, ["p4"] = TeamColor.Blue },
            TeamScores = new() { [TeamColor.Red] = 2000, [TeamColor.Blue] = 1000 },
        };
        var lb = Scorer.Leaderboard(state);
        Assert.Equal(TeamColor.Red, lb.Entries.Single(e => e.PlayerId == "p1").Team);
        Assert.Equal(2000, lb.Teams![TeamColor.Red]);
    }

    [Fact]
    public void Podium_excludes_the_teacher_and_reranks_students()
    {
        var state = TestKit.NewState(5, teacher: true);
        int[] scores = [300, 800, 800, 100, 5000];
        for (var i = 0; i < 5; i++)
            state.Players[i].Score = scores[i];
        var podium = Scorer.Podium(state);
        Assert.Equal(new[] { "p2", "p3", "p1" }, podium.Select(e => e.PlayerId));
        Assert.Equal(new[] { 1, 1, 3 }, podium.Select(e => e.Rank));
    }
}
