using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Tests.Infrastructure;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class ProbeContextTextTests
{
    private static readonly DateTimeOffset T0 = ProbeTestKit.QuizStart.AddMinutes(4);

    private static string? For(int? rankUpSecondsAgo, int rank = 2, bool afterLag = false, double extraMs = 0)
    {
        var state = ProbeTestKit.QuizState(2);
        var player = state.Players[0];
        player.Rank = rank;
        player.LastRankImprovedAt = rankUpSecondsAgo is { } s ? T0.AddSeconds(-s).AddMilliseconds(-extraMs) : null;
        var ctx = ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), new RecordingRoomOutput());
        return ProbeContextText.For(ctx, player, afterLag);
    }

    [Fact]
    public void Rank_up_within_the_window() => Assert.Equal("4 s po postupu na 2. místo", For(4));

    [Fact]
    public void Partial_seconds_are_floored() => Assert.Equal("4 s po postupu na 1. místo", For(4, rank: 1, extraMs: 900));

    [Fact]
    public void Right_at_the_rank_up() => Assert.Equal("hned po postupu na 3. místo", For(0, rank: 3));

    [Fact]
    public void Edge_of_the_window_counts_but_after_it_not()
    {
        Assert.Equal("10 s po postupu na 2. místo", For(10));
        Assert.Null(For(11));
    }

    [Fact]
    public void No_rank_up_no_context() => Assert.Null(For(null));

    [Fact]
    public void After_lag_wins() => Assert.Equal("hned po výpadku", For(3, afterLag: true));
}
