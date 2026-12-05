using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Tests.Game.Domain;

public sealed class DeadlinesTests
{
    private static readonly DateTimeOffset T = TestKit.LessonStart;

    [Fact]
    public void Next_is_the_earliest_deadline_and_only_lifetime_while_paused()
    {
        var s = TestKit.NewState(players: 1);
        s.PhaseEndsAt = T.AddMinutes(10);
        s.Quiz.Current = new RoundState { EndsAt = T.AddSeconds(60) };
        s.Asks.Add(new AskState { ExpiresAt = T.AddSeconds(15) });
        var o = new GameOptions();

        Assert.Equal(T.AddSeconds(15), Deadlines.Next(s, o));

        s.Pause.IsPaused = true;
        Assert.Equal(s.ExpiresAt, Deadlines.Next(s, o));
    }

    [Fact]
    public void Shift_moves_future_deadlines_only()
    {
        var s = TestKit.NewState(players: 1);
        var pausedAt = T.AddSeconds(30);
        s.PhaseEndsAt = T.AddMinutes(10);
        s.Quiz.HardRevealAt = T.AddMinutes(10);
        s.Quiz.Current = new RoundState { UnlockAt = T.AddSeconds(1.5), EndsAt = T.AddSeconds(61.5) };
        s.Players[0].LockedUntil = T.AddSeconds(10);    // already past at pausedAt
        var expires = s.ExpiresAt;

        Deadlines.ShiftForPause(s, TimeSpan.FromSeconds(8), pausedAt);

        Assert.Equal(T.AddMinutes(10).AddSeconds(8), s.PhaseEndsAt);
        Assert.Equal(T.AddMinutes(10).AddSeconds(8), s.Quiz.HardRevealAt);
        Assert.Equal(T.AddSeconds(1.5), s.Quiz.Current.UnlockAt);
        Assert.Equal(T.AddSeconds(69.5), s.Quiz.Current.EndsAt);
        Assert.Equal(T.AddSeconds(10), s.Players[0].LockedUntil);
        Assert.Equal(expires, s.ExpiresAt);
    }
}
