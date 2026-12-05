using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Rounds;

public class RoundCloseTests
{
    /// <summary>FastOptions: 10 s answer window, so remaining = (10 000 − ms) / 10 000.</summary>
    [Fact]
    public void Correct_answers_score_base_plus_speed_and_timeouts_score_nothing()
    {
        var h = new RoundHarness(3);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.RightTap(1));              // remaining 1 → 1300
        h.Answer(2, h.RightTap(2), 5000);        // remaining 0.5 → 1150
        h.Close();

        Assert.Equal(RoundResult.Correct, h.Entry(1).Result);
        Assert.Equal(1300, h.Entry(1).PointsGained);
        Assert.Equal(1300, h.P(1).Score);
        Assert.Equal(1150, h.Entry(2).PointsGained);
        Assert.Equal(RoundResult.Timeout, h.Entry(3).Result);
        Assert.Equal(0, h.Entry(3).PointsGained);
        Assert.True(h.Round.Ended);
        Assert.Equal(h.Round.EndsAt, h.Round.EndedAt);
    }

    [Fact]
    public void The_last_submission_scores()
    {
        var h = new RoundHarness(2);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.RightTap(1), 0);
        h.Answer(1, h.WrongTap(1), 1000);
        h.Answer(2, h.WrongTap(2), 0);
        h.Answer(2, h.RightTap(2), 2000);
        h.Close();
        Assert.Equal(RoundResult.Wrong, h.Entry(1).Result);
        Assert.Equal(0, h.Entry(1).PointsGained);
        Assert.Equal(RoundResult.Correct, h.Entry(2).Result);
        Assert.Equal(1240, h.Entry(2).PointsGained);
    }

    [Fact]
    public void Verifying_beats_the_fastest_unverified_answer()
    {
        var h = new RoundHarness(3);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.RightTap(1), 0);                 // fastest, unverified: 1300
        h.Verify(2, ms: 9000);
        h.Answer(2, h.RightTap(2), 9999);              // slowest, verified: 1500
        h.Answer(3, h.RightTap(3), 0);
        h.Verify(3, ms: 100);                          // verified after answering: no bonus
        h.Close();
        Assert.Equal(1300, h.Entry(1).PointsGained);
        Assert.Equal(1500, h.Entry(2).PointsGained);
        Assert.True(h.Entry(2).PointsGained > h.Entry(1).PointsGained);
        Assert.Equal(1300, h.Entry(3).PointsGained);
    }

    [Fact]
    public void Streak_multiplier_grows_and_resets()
    {
        var h = new RoundHarness(1);
        for (var i = 0; i < 3; i++)
        {
            h.Start(RoundKind.TapFlag, RoundMode.Common, i + 1);
            h.Answer(1, h.RightTap(1), 9_999);   // no speed bonus
            h.Close();
        }

        Assert.Equal(3, h.P(1).CorrectStreak);
        Assert.Equal(1000 + 1100 + 1200, h.P(1).Score);
        h.Start(RoundKind.TapFlag, RoundMode.Common, 4);
        h.Answer(1, h.WrongTap(1));
        h.Close();
        Assert.Equal(0, h.P(1).CorrectStreak);
        h.Start(RoundKind.TapFlag, RoundMode.Common, 5);
        h.Close();
        Assert.Equal(0, h.P(1).CorrectStreak);
    }

    [Fact]
    public void X2_is_consumed_by_the_next_correct_answer_only()
    {
        var h = new RoundHarness(1);
        h.P(1).Inventory.X2 = 1;
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1));
        h.Close();
        Assert.Equal(1, h.P(1).Inventory.X2);

        h.Start(RoundKind.TapFlag, RoundMode.Common, 2);
        h.Answer(1, h.RightTap(1), 9_999);
        h.Close();
        Assert.Equal(0, h.P(1).Inventory.X2);
        Assert.Equal(2000, h.Entry(1).PointsGained);
        Assert.Equal(new Inventory(0, 0, false), h.Out.Payloads<Inventory>(h.PlayerEvents(1, "Inventory")).Last());
    }

    [Fact]
    public void Difficulty_card_multiplies_personal_points()
    {
        var h = new RoundHarness(1, RoundTestContent.With([RoundTestContent.Scam("hard", level: 3)]));
        h.Engine.FixedLevel = 3;
        h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);
        h.Answer(1, h.RightTap(1), 9_999);
        h.Close();
        Assert.Equal(2000, h.Entry(1).PointsGained);
    }

    [Fact]
    public void Engine_gets_discrete_quiz_outcomes_with_weight_one_half()
    {
        var h = new RoundHarness(6);
        h.Engine.NextPick = Arm.LossFear;
        h.Start(RoundKind.TapFlag, RoundMode.Personal, 2);
        h.Answer(1, h.RightTap(1));                                        // Resisted
        h.Answer(2, h.WrongTap(2));                                        // Fell
        h.Answer(3, h.WrongTap(3), 10);
        h.Answer(3, h.RightTap(3), 20);                                    // Partial
        h.Verify(4, ms: 10);
        h.Answer(4, h.RightTap(4), 20);                                    // Verified
        h.Entry(5).AskId = "a1";
        h.Answer(5, h.RightTap(5), 20);                                    // Verified (asked)
        h.Close();                                                         // p6: timeout → no update

        Assert.Equal(
            new[] { Outcome.Resisted, Outcome.Fell, Outcome.Partial, Outcome.Verified, Outcome.Verified },
            h.Engine.Updates.Select(u => u.Outcome));
        Assert.All(h.Engine.Updates, u =>
        {
            Assert.Equal(Arm.LossFear, u.Arm);
            Assert.Equal(EngineConstants.QuizWeight, u.Weight);
        });
        var log = Assert.Single(h.P(2).QuizLog);
        Assert.Equal(Trigger.LossFear, log.Trigger);
        Assert.Equal(Outcome.Fell, log.Outcome);
        Assert.Equal("r1", log.RoundId);
        Assert.Equal(h.Round.EndsAt, log.At);
        Assert.Empty(h.P(6).QuizLog);
        Assert.Equal(0.5, h.P(2).Arms.Alpha[(int)Arm.LossFear] - 1);
    }

    [Fact]
    public void Var_stop_after_the_first_flagged_item_is_partial()
    {
        var h = new RoundHarness(3);
        h.Start(RoundKind.Var, RoundMode.Common);
        var items = h.ScenarioOf(1).Items;
        h.Answer(1, new StopAnswer(items[0].ItemId));     // too early → Fell
        h.Answer(2, new StopAnswer(items[2].ItemId));     // after the first flag → Partial
        h.Answer(3, new StopAnswer(items[1].ItemId));     // the right stop
        h.Close();
        Assert.Equal(new[] { Outcome.Fell, Outcome.Partial, Outcome.Resisted }, h.Engine.Updates.Select(u => u.Outcome));
        Assert.Equal(RoundResult.Wrong, h.Entry(2).Result);
        Assert.Equal(RoundResult.Correct, h.Entry(3).Result);
    }

    [Fact]
    public void Blitz_scores_per_right_card_and_updates_the_engine_per_scam_card()
    {
        var h = new RoundHarness(2);
        h.Start(RoundKind.Blitz, RoundMode.Common);
        var cards = h.Key(1).Cards!;
        var firstScam = cards.First(c => c.IsScam);
        h.Verify(1, firstScam.CardId);
        h.Answer(1, h.Swipe(1), 9_999);                  // all right, one verified scam card
        var wrongFirst = new SwipeAnswer([.. cards.Select(c => new SwipeMark(c.CardId, c == cards[0] ? !c.IsScam : c.IsScam))]);
        h.Answer(2, wrongFirst, 9_999);
        h.Close();

        Assert.Equal(RoundResult.Correct, h.Entry(1).Result);
        Assert.All(h.Entry(1).CardResults!.Values, Assert.True);
        Assert.Equal(500 + 333 + 333, h.Entry(1).PointsGained);   // the verified card's share includes 500/3
        Assert.Equal(RoundResult.Wrong, h.Entry(2).Result);
        Assert.False(h.Entry(2).CardResults![cards[0].CardId]);
        Assert.Equal(2 * 333, h.Entry(2).PointsGained);
        Assert.Equal(0, h.P(2).CorrectStreak);

        var scamCards = cards.Count(c => c.IsScam);
        Assert.Equal(2 * scamCards, h.Engine.Updates.Count);
        Assert.Equal(Outcome.Verified, h.Engine.Updates[0].Outcome);
    }

    [Fact]
    public void Bet_wins_base_plus_stake_and_loses_a_share_of_the_score()
    {
        var h = new RoundHarness(2);
        h.P(2).Score = 600;
        h.Start(RoundKind.Bet, RoundMode.Personal, 2);
        h.Answer(1, new BetAnswer(h.Key(1).CorrectOptionId!, 50));
        h.Answer(2, new BetAnswer(h.WrongOption(2).OptionId, 50));
        h.Close();
        Assert.Equal(1500, h.Entry(1).PointsGained);
        Assert.Equal(-300, h.Entry(2).PointsGained);
        Assert.Equal(300, h.P(2).Score);
        Assert.Equal(RoundResult.Wrong, h.Entry(2).Result);
    }

    [Fact]
    public void Team_scores_sum_members_and_the_best_team_gets_the_bonus()
    {
        var h = new RoundHarness(8);
        var round = h.Start(RoundKind.Team, RoundMode.Common, 4);
        var red = round.Teams!.Where(kv => kv.Value == TeamColor.Red).Select(kv => int.Parse(kv.Key[1..])).ToList();
        foreach (var n in red)
            h.Answer(n, h.RightOption(n), 9_999);
        var someoneElse = Enumerable.Range(1, 8).First(n => !red.Contains(n));
        h.Answer(someoneElse, h.RightOption(someoneElse), 9_999);
        h.Close();

        var scores = round.TeamScores!;
        Assert.Equal(red.Count * 1000, scores[TeamColor.Red]);
        Assert.Equal(1000, scores[round.Teams![h.P(someoneElse).PlayerId]]);
        Assert.Equal(4, scores.Count);
        Assert.All(red, n => Assert.Equal(1000 + h.Options.TeamBonus, h.Entry(n).PointsGained));
        Assert.Equal(1000, h.Entry(someoneElse).PointsGained);
        Assert.Equal(scores, RoundViews.EndedHost(round, h.State).TeamScores);
    }

    [Fact]
    public void Nobody_scoring_means_no_team_bonus()
    {
        var h = new RoundHarness(4);
        var round = h.Start(RoundKind.Team, RoundMode.Common, 4);
        h.Close();
        Assert.All(round.TeamScores!.Values, v => Assert.Equal(0, v));
        Assert.All(h.State.Players, p => Assert.Equal(0, p.Score));
    }

    [Fact]
    public void Domain_rounds_never_update_the_engine()
    {
        var h = new RoundHarness(2, RoundTestContent.Seed());
        h.Start(RoundKind.Domain, RoundMode.Personal, 2);
        h.Answer(1, h.RightOption(1));
        h.Answer(2, h.WrongOption(2));
        h.Close();
        Assert.Empty(h.Engine.Updates);
        Assert.Equal(RoundResult.Correct, h.Entry(1).Result);
        Assert.Equal(1300, h.Entry(1).PointsGained);
        Assert.Equal(RoundResult.Wrong, h.Entry(2).Result);
    }

    [Fact]
    public void Close_records_history_and_reranks()
    {
        var h = new RoundHarness(3);
        h.P(1).Score = 100;
        Hacek.Api.Features.Game.Scoring.Scorer.Rerank(h.Ctx());
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(3, h.RightTap(3));
        var close = h.Close();

        var summary = Assert.Single(h.State.Quiz.History);
        Assert.Equal("r1", summary.RoundId);
        Assert.Equal(1, summary.Answered);
        Assert.Equal(3, summary.Players);
        Assert.Equal(RoundKind.TapFlag, summary.Kind);
        Assert.Equal(["p3"], close.RankImprovedPlayerIds);
        Assert.Equal(1, h.P(3).Rank);
        Assert.Equal(2, h.P(1).Rank);
    }

    [Fact]
    public void A_pause_neither_inflates_nor_deflates_the_speed_bonus()
    {
        // Unpaused reference: p1 answers with 2 s left, p2 with 1 s left (10 s window).
        var plain = new RoundHarness(2);
        plain.Start(RoundKind.TapFlag, RoundMode.Common);
        plain.Answer(1, plain.RightTap(1), ms: 8000);
        plain.Answer(2, plain.RightTap(2), ms: 9000);
        plain.Close();

        // Same, but a 120 s pause falls between p1's answer and p2's.
        var paused = new RoundHarness(2);
        paused.Start(RoundKind.TapFlag, RoundMode.Common);
        paused.Answer(1, paused.RightTap(1), ms: 8000);
        var pausedAt = paused.At(8500);
        Deadlines.ShiftForPause(paused.State, TimeSpan.FromSeconds(120), pausedAt);
        // After the resume: 9 s of active time since unlock (UnlockAt is not shifted, it was already past).
        RoundFlow.Answer(paused.Ctx(paused.At(9000).AddSeconds(120)), paused.P(2), paused.Round.RoundId, paused.RightTap(2));
        paused.Close();

        Assert.Equal(plain.Entry(1).PointsGained, paused.Entry(1).PointsGained);
        Assert.Equal(plain.Entry(2).PointsGained, paused.Entry(2).PointsGained);
        Assert.True(paused.Entry(1).PointsGained > paused.Entry(2).PointsGained);
    }

    [Fact]
    public void Submissions_are_capped_and_an_early_wrong_still_counts_as_partial()
    {
        var h = new RoundHarness(2);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1), ms: 0);
        for (var i = 1; i <= 30; i++)
            h.Answer(1, h.RightTap(1), ms: i * 10);

        var entry = h.Entry(1);
        Assert.Equal(PlayerRoundState.MaxSubmissions, entry.Submissions.Count);
        Assert.All(entry.Submissions, sub => Assert.True(sub.Correct)); // the wrong one was dropped…
        Assert.True(entry.PriorWrong);                                    // …but not forgotten
        if (h.Key(1).IsScam && h.Key(1).Trigger is not null)
            Assert.Equal(Hacek.Engine.Outcome.Partial, AnswerEvaluator.QuizOutcome(h.Key(1), entry, h.ContentOf(1)));
    }
}
