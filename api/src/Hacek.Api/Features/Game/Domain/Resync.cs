// Owner: integrator. realtime.ts "Resync" — one ordered sequence per recipient, used after Join/HostJoin
// (to that connection) and after Resume (to every player via ToPlayer, to the host group via ToHost).

using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Api.Features.Game.Scoring;

namespace Hacek.Api.Features.Game.Domain;

public static class Resync
{
    /// <summary>PhaseChanged (videoUrl in video) · RoundStartedHost (round open) · RoundEndedHost (current round
    /// ended, quiz) · Leaderboard (always; zero scores before the first round) · ShopOpened (shop open) ·
    /// RevealHost (reveal/warm).</summary>
    public static IReadOnlyList<HostEvent> ForHost(RoomContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var s = ctx.State;
        var q = s.Quiz;
        var events = new List<HostEvent>
        {
            HostEvent.PhaseChanged(new PhaseChanged(s.Phase, s.PhaseEndsAt, s.Phase == Phase.Video ? ctx.Options.VideoUrl : null)),
        };

        if (s.Phase == Phase.Quiz && q.Current is { } round)
        {
            events.Add(round.Ended
                ? HostEvent.RoundEndedHost(RoundViews.EndedHost(round, s))
                : HostEvent.RoundStartedHost(RoundViews.StartedHost(round)));
        }
        events.Add(HostEvent.Leaderboard(Scorer.Leaderboard(s)));
        if (s.Phase == Phase.Quiz && q is { Step: QuizStep.Shop, StepEndsAt: { } shopEnds })
            events.Add(HostEvent.ShopOpened(new ShopOpenedHost(shopEnds)));
        if (s.Phase is Phase.Reveal or Phase.Warm && s.Reveal is { } reveal)
            events.Add(HostEvent.RevealHost(reveal.Host));
        return events;
    }

    /// <summary>PhaseChanged · RoundStartedPlayer (round open; answered flag) · RoundEndedPlayer (round ended and
    /// this player's chest unopened) · Leaderboard (always) · ShopOpened · Inventory (always) · Locked (LockedUntil &gt; Now) ·
    /// Probe (each open, ProbeFlow.OpenFor) · AskRequest (each pending, Asks.PendingFor) · RevealPlayer (reveal/warm).</summary>
    public static IReadOnlyList<PlayerEvent> ForPlayer(RoomContext ctx, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        var s = ctx.State;
        var q = s.Quiz;
        var events = new List<PlayerEvent> { PlayerEvent.PhaseChanged(new PhaseChanged(s.Phase, s.PhaseEndsAt)) };

        if (s.Phase == Phase.Quiz && q.Current is { } round && round.Players.TryGetValue(player.PlayerId, out var entry))
        {
            if (!round.Ended)
                events.Add(PlayerEvent.RoundStartedPlayer(RoundViews.StartedPlayer(round, player, ctx.Options)));
            else if (entry.ChestId is { } chestId && s.Chests.Exists(c => c.ChestId == chestId && c.PlayerId == player.PlayerId))
                events.Add(PlayerEvent.RoundEndedPlayer(RoundViews.EndedPlayer(round, player, s)));
        }
        events.Add(PlayerEvent.Leaderboard(Scorer.Leaderboard(s)));
        if (s.Phase == Phase.Quiz && q is { Step: QuizStep.Shop, StepEndsAt: { } shopEnds })
            events.Add(PlayerEvent.ShopOpened(new ShopOpenedPlayer(Shop.Items(ctx.Options), shopEnds)));
        events.Add(PlayerEvent.Inventory(player.Inventory.ToContract()));
        if (player.LockedUntil is { } until && until > ctx.Now)
            events.Add(PlayerEvent.Locked(new Locked(until, LockReason.WrongStreak)));
        foreach (var probe in ProbeFlow.OpenFor(s, player.PlayerId))
            events.Add(PlayerEvent.Probe(probe));
        foreach (var ask in Asks.PendingFor(s, player.PlayerId))
            events.Add(PlayerEvent.AskRequest(ask));
        if (s.Phase is Phase.Reveal or Phase.Warm && s.Reveal is { } reveal && reveal.Players.TryGetValue(player.PlayerId, out var deck))
            events.Add(PlayerEvent.RevealPlayer(deck));
        return events;
    }
}
