using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Rounds;

public class AnswerEvaluatorTests
{
    private static readonly Scenario S = RoundTestContent.Scam("s").Scenario;

    private static AnswerKey Key(bool scam = true, Trigger? trigger = Trigger.Urgency) => new()
    {
        ScenarioIds = ["s"],
        IsScam = scam,
        Trigger = trigger,
        FlagZoneIds = ["s-z2", "s-z5"],
        CorrectOptionId = "s-o2",
        CorrectItemId = "s-i2",
        FlaggedItemIds = ["s-i2", "s-i4"],
    };

    private static AnswerKey BlitzKey() => new()
    {
        IsScam = true,
        Trigger = Trigger.Reward,
        Cards =
        [
            new BlitzCardKey { CardId = "k1", IsScam = true, Trigger = Trigger.Reward },
            new BlitzCardKey { CardId = "k2", IsScam = false },
            new BlitzCardKey { CardId = "k3", IsScam = true, Trigger = Trigger.Crowd },
        ],
    };

    private static readonly BlitzContent Blitz = new([new("k1", S), new("k2", S), new("k3", S)]);

    private static Submission Sub(Answer a, bool correct, int second) =>
        new() { Answer = a, Correct = correct, At = TestKit.LessonStart.AddSeconds(second) };

    [Fact]
    public void Grades_each_kind()
    {
        var key = Key();
        Assert.True(AnswerEvaluator.IsCorrect(key, new TapAnswer("s-z5")));
        Assert.False(AnswerEvaluator.IsCorrect(key, new TapAnswer("s-z1")));
        Assert.True(AnswerEvaluator.IsCorrect(key, new StopAnswer("s-i4")));     // any flagged item
        Assert.False(AnswerEvaluator.IsCorrect(key, new StopAnswer("s-i3")));
        Assert.True(AnswerEvaluator.IsCorrect(key, new OptionAnswer("s-o2")));
        Assert.False(AnswerEvaluator.IsCorrect(key, new OptionAnswer("s-o1")));
        Assert.True(AnswerEvaluator.IsCorrect(key, new BetAnswer("s-o2", 0)));
        Assert.False(AnswerEvaluator.IsCorrect(key, new BetAnswer("s-o3", 100)));
        Assert.False(AnswerEvaluator.IsCorrect(new AnswerKey(), new OptionAnswer("x")));
    }

    [Fact]
    public void Blitz_is_correct_only_when_every_card_is_right()
    {
        var key = BlitzKey();
        var allRight = new SwipeAnswer([new("k1", true), new("k2", false), new("k3", true)]);
        var oneWrong = new SwipeAnswer([new("k1", true), new("k2", true), new("k3", true)]);
        Assert.True(AnswerEvaluator.IsCorrect(key, allRight));
        Assert.False(AnswerEvaluator.IsCorrect(key, oneWrong));
        Assert.Equal(new Dictionary<string, bool> { ["k1"] = true, ["k2"] = false, ["k3"] = true },
            AnswerEvaluator.CardResults(key, oneWrong));
        Assert.False(AnswerEvaluator.CardResults(key, new SwipeAnswer([new("k1", true)]))["k3"]);
    }

    [Fact]
    public void Well_formed_answers_match_kind_and_ids()
    {
        var tap = new TapFlagContent(S);
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.TapFlag, tap, new TapAnswer("s-z4")));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.TapFlag, tap, new TapAnswer("nope")));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.TapFlag, tap, new OptionAnswer("s-o1")));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Var, tap, new TapAnswer("s-z4")));   // kind mismatch

        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.Var, new VarContent(S), new StopAnswer("s-i3")));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Var, new VarContent(S), new StopAnswer("s-z3")));

        Option[] options = [new("s-o1", "a"), new("s-o2", "b")];
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.LiveChat, new LiveChatContent(S, options), new OptionAnswer("s-o1")));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.LiveChat, new LiveChatContent(S, options), new OptionAnswer("s-o9")));
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.Team, new TeamContent(S, options), new OptionAnswer("s-o2")));
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.Domain, new DomainContent("?", options), new OptionAnswer("s-o2")));
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.Bet, new BetContent(S, options), new BetAnswer("s-o2", 100)));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Bet, new BetContent(S, options), new BetAnswer("s-o2", 101)));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Bet, new BetContent(S, options), new BetAnswer("s-o2", -1)));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Bet, new BetContent(S, options), new OptionAnswer("s-o2")));
    }

    [Fact]
    public void Blitz_needs_exactly_one_mark_per_card()
    {
        Assert.True(AnswerEvaluator.IsWellFormed(RoundKind.Blitz, Blitz,
            new SwipeAnswer([new("k3", true), new("k1", false), new("k2", true)])));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Blitz, Blitz, new SwipeAnswer([new("k1", true), new("k2", true)])));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Blitz, Blitz,
            new SwipeAnswer([new("k1", true), new("k1", false), new("k2", true)])));
        Assert.False(AnswerEvaluator.IsWellFormed(RoundKind.Blitz, Blitz,
            new SwipeAnswer([new("k1", true), new("k2", false), new("k9", true)])));
    }

    [Fact]
    public void Quiz_outcome_table()
    {
        var key = Key();
        var right = new TapAnswer("s-z2");
        var wrong = new TapAnswer("s-z1");

        Assert.Null(AnswerEvaluator.QuizOutcome(key, new PlayerRoundState()));   // timeout → no update

        var rightFirst = new PlayerRoundState { Submissions = [Sub(right, true, 1)] };
        Assert.Equal(Outcome.Resisted, AnswerEvaluator.QuizOutcome(key, rightFirst));

        var wrongFinal = new PlayerRoundState { Submissions = [Sub(right, true, 1), Sub(wrong, false, 2)] };
        Assert.Equal(Outcome.Fell, AnswerEvaluator.QuizOutcome(key, wrongFinal));

        var changedToRight = new PlayerRoundState { Submissions = [Sub(wrong, false, 1), Sub(right, true, 2)] };
        Assert.Equal(Outcome.Partial, AnswerEvaluator.QuizOutcome(key, changedToRight));

        var verified = new PlayerRoundState { Submissions = [Sub(right, true, 5)], VerifiedAt = TestKit.LessonStart.AddSeconds(3) };
        Assert.Equal(Outcome.Verified, AnswerEvaluator.QuizOutcome(key, verified));

        var verifiedTooLate = new PlayerRoundState { Submissions = [Sub(right, true, 5)], VerifiedAt = TestKit.LessonStart.AddSeconds(6) };
        Assert.Equal(Outcome.Resisted, AnswerEvaluator.QuizOutcome(key, verifiedTooLate));

        var asked = new PlayerRoundState { Submissions = [Sub(right, true, 5)], AskId = "a1" };
        Assert.Equal(Outcome.Verified, AnswerEvaluator.QuizOutcome(key, asked));

        var verifiedButWrong = new PlayerRoundState { Submissions = [Sub(wrong, false, 5)], VerifiedAt = TestKit.LessonStart };
        Assert.Equal(Outcome.Fell, AnswerEvaluator.QuizOutcome(key, verifiedButWrong));
    }

    [Fact]
    public void Quiz_outcome_is_null_without_a_trigger_or_for_legit_and_blitz_keys()
    {
        var entry = new PlayerRoundState { Submissions = [Sub(new TapAnswer("s-z2"), true, 1)] };
        Assert.Null(AnswerEvaluator.QuizOutcome(Key(trigger: null), entry));
        Assert.Null(AnswerEvaluator.QuizOutcome(Key(scam: false), entry));
        Assert.Null(AnswerEvaluator.QuizOutcome(BlitzKey(), entry));
    }

    [Fact]
    public void Var_stop_after_the_first_flagged_item_is_partial_before_it_fell()
    {
        var key = Key();
        var content = new VarContent(S);
        var late = new PlayerRoundState { Submissions = [Sub(new StopAnswer("s-i3"), false, 1)] };
        var early = new PlayerRoundState { Submissions = [Sub(new StopAnswer("s-i1"), false, 1)] };
        Assert.Equal(Outcome.Partial, AnswerEvaluator.QuizOutcome(key, late, content));
        Assert.Equal(Outcome.Fell, AnswerEvaluator.QuizOutcome(key, early, content));
        Assert.Equal(Outcome.Fell, AnswerEvaluator.QuizOutcome(key, late));      // without content: no late detection
    }

    [Fact]
    public void Blitz_outcomes_per_scam_card()
    {
        var key = BlitzKey();
        var entry = new PlayerRoundState
        {
            Submissions = [Sub(new SwipeAnswer([new("k1", true), new("k2", false), new("k3", false)]), false, 2)],
            VerifiedCardIds = ["k1"],
        };
        Assert.Equal(new[] { (Trigger.Reward, Outcome.Verified), (Trigger.Crowd, Outcome.Fell) }, AnswerEvaluator.BlitzOutcomes(key, entry));
        Assert.Empty(AnswerEvaluator.BlitzOutcomes(key, new PlayerRoundState()));
    }

    [Fact]
    public void Final_kinds()
    {
        Assert.True(AnswerEvaluator.IsFinalKind(RoundKind.Domain));
        Assert.True(AnswerEvaluator.IsFinalKind(RoundKind.Bet));
        Assert.True(AnswerEvaluator.IsFinalKind(RoundKind.Blitz));
        Assert.False(AnswerEvaluator.IsFinalKind(RoundKind.TapFlag));
        Assert.False(AnswerEvaluator.IsFinalKind(RoundKind.LiveChat));
        Assert.False(AnswerEvaluator.IsFinalKind(RoundKind.Var));
        Assert.False(AnswerEvaluator.IsFinalKind(RoundKind.Team));
    }
}
