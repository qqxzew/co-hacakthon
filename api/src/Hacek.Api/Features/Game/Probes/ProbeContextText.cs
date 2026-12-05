// Owner: probes. Display-only context; NEVER an engine input.

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game.Probes;

public static class ProbeContextText
{
    public const string AfterLag = "hned po výpadku";

    /// <summary>"{n} s po postupu na {rank}. místo" when the player's rank improved within RankUpWindowSeconds
    /// ("hned po postupu na {rank}. místo" under one second); "hned po výpadku" when <paramref name="afterLag"/>
    /// (supportRestore episode); otherwise null.</summary>
    public static string? For(RoomContext ctx, PlayerState player, bool afterLag)
    {
        if (afterLag)
            return AfterLag;
        if (!IsRecentRankUp(ctx, player))
            return null;

        var seconds = (int)Math.Floor((ctx.Now - player.LastRankImprovedAt!.Value).TotalSeconds);
        return seconds < 1
            ? $"hned po postupu na {player.Rank}. místo"
            : $"{seconds} s po postupu na {player.Rank}. místo";
    }

    /// <summary>Rank improved within the last RankUpWindowSeconds (and the player has a rank).</summary>
    public static bool IsRecentRankUp(RoomContext ctx, PlayerState player) =>
        player is { LastRankImprovedAt: { } at, Rank: > 0 }
        && at <= ctx.Now
        && ctx.Now - at <= TimeSpan.FromSeconds(ctx.Options.RankUpWindowSeconds);
}
