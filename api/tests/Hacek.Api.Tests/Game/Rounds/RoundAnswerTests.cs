using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;

namespace Hacek.Api.Tests.Game.Rounds;

public class RoundAnswerTests
{
    private static HubErrorCode Code(Action act) => Assert.Throws<GameException>(act).Code;

    [Fact]
    public void Rejections_follow_the_documented_order()
    {
        var h = new RoundHarness(3);
        var round = h.Start(RoundKind.TapFlag, RoundMode.Common);
        var tap = h.RightTap(1);

        Assert.Equal(HubErrorCode.NotUnlocked, Code(() => RoundFlow.Answer(h.Ctx(round.StartedAt), h.P(1), round.RoundId, tap)));
        Assert.Equal(HubErrorCode.RoundOver, Code(() => RoundFlow.Answer(h.Ctx(h.At()), h.P(1), "r99", tap)));
        Assert.Equal(HubErrorCode.RoundOver, Code(() => RoundFlow.Answer(h.Ctx(round.EndsAt), h.P(1), round.RoundId, tap)));
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Answer(1, new OptionAnswer("x"))));
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Answer(1, new TapAnswer("unknown-zone"))));

        h.P(2).LockedUntil = h.At(5000);
        Assert.Equal(HubErrorCode.Locked, Code(() => h.Answer(2, tap, 1000)));
        // A stale round id wins over the lock (RoundOver before Locked).
        Assert.Equal(HubErrorCode.RoundOver, Code(() => RoundFlow.Answer(h.Ctx(h.At(1000)), h.P(2), "r0", tap)));
        h.Answer(2, tap, 5000);     // lock over

        var outsider = new PlayerState { PlayerId = "p77" };
        h.State.Players.Add(outsider);
        Assert.Equal(HubErrorCode.Invalid, Code(() => RoundFlow.Answer(h.Ctx(h.At()), outsider, round.RoundId, tap)));

        Assert.Empty(h.Entry(1).Submissions);   // rejected calls changed nothing
    }

    [Fact]
    public void Wrong_phase_without_a_round_or_outside_the_quiz()
    {
        var h = new RoundHarness(1);
        Assert.Equal(HubErrorCode.WrongPhase, Code(() => RoundFlow.RequireOpen(h.Ctx(), "p1", "r1")));
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.State.Phase = Phase.Reveal;
        Assert.Equal(HubErrorCode.WrongPhase, Code(() => RoundFlow.RequireOpen(h.Ctx(h.At()), "p1", h.Round.RoundId)));
        h.State.Phase = Phase.Quiz;
        h.Round.Ended = true;
        Assert.Equal(HubErrorCode.RoundOver, Code(() => RoundFlow.RequireOpen(h.Ctx(h.At()), "p1", h.Round.RoundId)));
    }

    [Theory]
    [InlineData(RoundKind.TapFlag)]
    [InlineData(RoundKind.LiveChat)]
    [InlineData(RoundKind.Var)]
    [InlineData(RoundKind.Team)]
    public void Changeable_kinds_accept_new_answers_until_the_end(RoundKind kind)
    {
        var h = new RoundHarness(2);
        h.Start(kind, RoundMode.Common, 4);
        Answer right = kind switch
        {
            RoundKind.TapFlag => h.RightTap(1),
            RoundKind.Var => new StopAnswer(h.Key(1).CorrectItemId!),
            _ => h.RightOption(1),
        };
        Answer wrong = kind switch
        {
            RoundKind.TapFlag => h.WrongTap(1),
            RoundKind.Var => new StopAnswer(h.ScenarioOf(1).Items[0].ItemId),
            _ => h.WrongOption(1),
        };

        Assert.False(h.Answer(1, wrong, 100).Final);
        Assert.False(h.Answer(1, right, 200).Final);
        Assert.False(h.Answer(1, wrong, 300).Final);
        Assert.Equal(new[] { false, true, false }, h.Entry(1).Submissions.Select(s => s.Correct));
        Assert.False(h.Entry(1).Final);
    }

    [Fact]
    public void Final_kinds_reject_a_second_answer()
    {
        var bet = new RoundHarness(1);
        bet.Start(RoundKind.Bet, RoundMode.Personal, 2);
        Assert.True(bet.Answer(1, new BetAnswer(bet.Key(1).CorrectOptionId!, 40)).Final);
        Assert.Equal(HubErrorCode.AlreadyAnswered, Code(() => bet.Answer(1, new BetAnswer(bet.Key(1).CorrectOptionId!, 40), 10)));
        var stake = new RoundHarness(1);
        stake.Start(RoundKind.Bet, RoundMode.Personal, 2);
        Assert.Equal(HubErrorCode.Invalid, Code(() => stake.Answer(1, new BetAnswer(stake.Key(1).CorrectOptionId!, 101))));

        var blitz = new RoundHarness(1);
        blitz.Start(RoundKind.Blitz, RoundMode.Common);
        Assert.True(blitz.Answer(1, blitz.Swipe(1)).Final);
        Assert.Equal(HubErrorCode.AlreadyAnswered, Code(() => blitz.Answer(1, blitz.Swipe(1), 10)));

        var domain = new RoundHarness(1);
        domain.Start(RoundKind.Domain, RoundMode.Personal, 2);
        Assert.True(domain.Answer(1, domain.WrongOption(1)).Final);
        Assert.Equal(HubErrorCode.AlreadyAnswered, Code(() => domain.Answer(1, domain.RightOption(1), 10)));
        Assert.False(domain.Entry(1).Submissions[0].Correct);
    }

    [Fact]
    public void Blitz_swipe_must_mark_every_card()
    {
        var h = new RoundHarness(1);
        h.Start(RoundKind.Blitz, RoundMode.Common);
        var full = h.Swipe(1);
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Answer(1, new SwipeAnswer([.. full.Marks.Take(2)]))));
        Assert.False(h.Entry(1).Final);
    }

    [Fact]
    public void Answer_count_goes_to_the_host_only_when_it_changes()
    {
        var h = new RoundHarness(3);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1), 10);
        h.Answer(1, h.RightTap(1), 20);
        h.Answer(2, h.RightTap(2), 30);

        var counts = h.Out.Payloads<AnswerCount>(h.HostEvents("AnswerCount"));
        Assert.Equal(new[] { new AnswerCount("r1", 1, 3), new AnswerCount("r1", 2, 3) }, counts);
    }

    [Fact]
    public void Three_wrong_submissions_lock_the_player()
    {
        var h = new RoundHarness(1);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1), 10);
        h.Answer(1, h.WrongTap(1), 20);
        Assert.Equal(2, h.P(1).WrongStreak);
        h.Answer(1, h.WrongTap(1), 30);

        Assert.Equal(0, h.P(1).WrongStreak);
        Assert.Equal(h.At(30).AddMilliseconds(h.Options.LockMs), h.P(1).LockedUntil);
        var locked = h.Out.Payloads<Locked>(h.PlayerEvents(1, "Locked")).Single();
        Assert.Equal(new Locked(h.At(30 + h.Options.LockMs), LockReason.WrongStreak), locked);
        Assert.Equal(HubErrorCode.Locked, Code(() => h.Answer(1, h.RightTap(1), 40)));
        h.Answer(1, h.RightTap(1), 30 + h.Options.LockMs);
    }

    [Fact]
    public void A_right_answer_resets_the_wrong_streak()
    {
        var h = new RoundHarness(1);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1), 10);
        h.Answer(1, h.WrongTap(1), 20);
        h.Answer(1, h.RightTap(1), 30);
        h.Answer(1, h.WrongTap(1), 40);
        Assert.Equal(1, h.P(1).WrongStreak);
        Assert.Null(h.P(1).LockedUntil);
    }

    [Fact]
    public void A_shield_absorbs_one_wrong_submission()
    {
        var h = new RoundHarness(1);
        h.P(1).Inventory.Shields = 1;
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.WrongTap(1), 10);
        Assert.Equal(0, h.P(1).Inventory.Shields);
        Assert.Equal(0, h.P(1).WrongStreak);
        Assert.Equal(new Inventory(0, 0, false), h.Out.Payloads<Inventory>(h.PlayerEvents(1, "Inventory")).Single());

        h.Answer(1, h.WrongTap(1), 20);
        h.Answer(1, h.WrongTap(1), 30);
        Assert.Null(h.P(1).LockedUntil);
        h.Answer(1, h.WrongTap(1), 40);
        Assert.NotNull(h.P(1).LockedUntil);
    }

    [Fact]
    public void Verify_returns_the_real_sender_and_records_the_time()
    {
        var h = new RoundHarness(2);
        h.Start(RoundKind.TapFlag, RoundMode.Common);
        var result = h.Verify(1, ms: 500);
        Assert.Equal("+420 7XX XXX 532 · neověřený účet", result.RealSender);
        Assert.Equal("Ověř si to jinou cestou.", result.Hint);
        Assert.Equal(h.At(500), h.Entry(1).VerifiedAt);
        h.Verify(1, ms: 900);
        Assert.Equal(h.At(500), h.Entry(1).VerifiedAt);      // first verify counts
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Verify(2, "k1")));
        Assert.Equal(HubErrorCode.RoundOver, Code(() => RoundFlow.Verify(h.Ctx(h.Round.EndsAt), h.P(2), h.Round.RoundId, null)));
    }

    [Fact]
    public void Verify_in_blitz_needs_a_known_card()
    {
        var h = new RoundHarness(1);
        h.Start(RoundKind.Blitz, RoundMode.Common);
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Verify(1)));
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Verify(1, "k9")));

        var legit = h.Key(1).Cards!.First(c => !c.IsScam);
        Assert.Equal(new VerifyResult("Vapor · ověřený odesílatel", null), h.Verify(1, legit.CardId));
        var scam = h.Key(1).Cards!.First(c => c.IsScam);
        Assert.EndsWith("neověřený účet", h.Verify(1, scam.CardId).RealSender);
        Assert.Equal(new[] { legit.CardId, scam.CardId }, h.Entry(1).VerifiedCardIds);
    }

    [Fact]
    public void Domain_rounds_cannot_be_verified()
    {
        var h = new RoundHarness(1, RoundTestContent.Seed());
        h.Start(RoundKind.Domain, RoundMode.Personal, 2);
        Assert.Equal(HubErrorCode.Invalid, Code(() => h.Verify(1)));
        Assert.Null(h.Entry(1).VerifiedAt);
    }
}
