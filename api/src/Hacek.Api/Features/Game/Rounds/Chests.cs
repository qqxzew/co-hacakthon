// Owner: rounds-scoring.

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;

namespace Hacek.Api.Features.Game.Rounds;

/// <summary>Chest offers after a correct answer, and opening them (pick 1 of 3; contents decided at open).
/// Whether a chest carries the reward probe is decided by the probes slice (PlayerState.ChestProbeWanted);
/// nothing in a chest outcome hints at probes (stealth).</summary>
public static class Chests
{
    /// <summary>Share of the class (by score) that counts as "bottom" for the comeback chest.</summary>
    public const double ComebackShare = 0.3;

    // Cumulative odds of the non-probe contents.
    private const double CoinsUpTo = 0.40;
    private const double X2UpTo = 0.55;
    private const double ShieldUpTo = 0.70;
    private const double TakeUpTo = 0.85;
    private const double SwapUpTo = 0.90;

    /// <summary>Called by RoundFlow.Close per participant (after every participant was scored). Only after a
    /// correct answer (every chest, so the probe chest is indistinguishable): player.ChestProbeWanted → armed
    /// chest (ProbeArmed, flag cleared; a wrong answer keeps the flag for the next correct one), else
    /// Chance(ChestChance), or in the bottom 30 % Chance(ComebackChestChance). The chest expires at the next
    /// round start (ExpiresAt = Now + GapMs).</summary>
    public static ChestOffer? MaybeOffer(RoomContext ctx, RoundState round, PlayerState player, bool correct)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(player);

        if (!correct)
            return null;
        var armed = player.ChestProbeWanted;
        if (armed)
            player.ChestProbeWanted = false;
        else if (!ctx.Rng.Chance(IsBottom(ctx.State, player) ? ctx.Options.ComebackChestChance : ctx.Options.ChestChance))
            return null;

        var chest = new ChestState
        {
            ChestId = ctx.NewChestId(),
            PlayerId = player.PlayerId,
            RoundId = round.RoundId,
            OfferedAt = ctx.Now,
            ExpiresAt = ctx.Options.WaitForHostAfterRound
                ? DateTimeOffset.MaxValue
                : ctx.Now.AddMilliseconds(ctx.Options.GapMs),
            ProbeArmed = armed,
        };
        ctx.State.Chests.Add(chest);
        return new ChestOffer(chest.ChestId);
    }

    /// <summary>Bottom 30 % by score: at least 70 % of the other players have a strictly higher score (so nobody
    /// is "bottom" while everyone is tied).</summary>
    public static bool IsBottom(RoomState state, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(player);
        var n = state.Players.Count;
        if (n < 2)
            return false;
        var above = state.Players.Count(p => p.Score > player.Score);
        return above >= (1 - ComebackShare) * n;
    }

    /// <summary>Invalid (slot outside 0..2, checked by the hub too) · Expired (unknown/expired/other player's chest).
    /// ProbeArmed (and the player still under the probe limit) → ChestProbe (the integrator then calls
    /// ProbeFlow.DeliverChestProbe). Otherwise weighted:
    /// coins 100–400 (40 %), x2 (15 %), shield (15 %), take 100–300 from the player ranked just above (15 %,
    /// victim's shield absorbs it → amount 0, victim gets Inventory), swap scores with the player ranked just above
    /// (5 %, only if that player is not the teacher), coins otherwise (also when nobody is above). Emits Inventory
    /// when inventory changed; re-ranks after a score change. Removes the chest.</summary>
    public static ChestItem Open(RoomContext ctx, PlayerState player, string chestId, int slot)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        Guard.Ensure(slot is >= 0 and <= 2, HubErrorCode.Invalid);
        var chest = ctx.State.Chests.Find(c => c.ChestId == chestId);
        Guard.Ensure(chest is not null && chest.PlayerId == player.PlayerId && chest.ExpiresAt > ctx.Now, HubErrorCode.Expired);

        ctx.State.Chests.Remove(chest!);
        // At the probe limit (e.g. the photo tile was clicked meanwhile) no probe could follow: a normal roll.
        if (chest!.ProbeArmed && player.ProbeCount < ctx.Options.MaxProbesPerPlayer && ctx.State.Settings.TrapsEnabled)
            return new ChestProbe();

        var roll = ctx.Rng.NextDouble();
        ChestItem item;
        if (roll < CoinsUpTo)
            item = Coins(ctx, player);
        else if (roll < X2UpTo)
        {
            player.Inventory.X2++;
            SendInventory(ctx, player);
            item = new ChestX2();
        }
        else if (roll < ShieldUpTo)
        {
            player.Inventory.Shields++;
            SendInventory(ctx, player);
            item = new ChestShield();
        }
        else if (roll < TakeUpTo)
            item = Take(ctx, player);
        else if (roll < SwapUpTo)
            item = Swap(ctx, player);
        else
            item = Coins(ctx, player);

        return item;
    }

    /// <summary>Drops chests whose ExpiresAt ≤ Now (silently: the client hides the offer on RoundStarted).</summary>
    public static void ExpireDue(RoomContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ctx.State.Chests.RemoveAll(c => c.ExpiresAt <= ctx.Now);
    }

    /// <summary>The player ranked just above: the lowest score strictly above this player's; within a tie the one
    /// latest in join order (closest in ranking order). Null for the leader.</summary>
    public static PlayerState? JustAbove(RoomState state, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(player);
        PlayerState? best = null;
        foreach (var p in state.Players)
        {
            if (p.PlayerId == player.PlayerId || p.Score <= player.Score)
                continue;
            if (best is null || p.Score <= best.Score)
                best = p;
        }

        return best;
    }

    private static ChestCoins Coins(RoomContext ctx, PlayerState player)
    {
        var amount = ctx.Rng.Next(2, 9) * 50;      // 100..400
        Scorer.Award(player, amount);
        Scorer.Rerank(ctx);
        return new ChestCoins(amount);
    }

    private static ChestItem Take(RoomContext ctx, PlayerState player)
    {
        var victim = JustAbove(ctx.State, player);
        if (victim is null)
            return Coins(ctx, player);

        var amount = ctx.Rng.Next(2, 7) * 50;      // 100..300
        if (victim.Inventory.Shields > 0)
        {
            victim.Inventory.Shields--;
            SendInventory(ctx, victim);
            return new ChestTake(0, victim.Nick);
        }

        var taken = -Scorer.Award(victim, -amount);
        Scorer.Award(player, taken);
        Scorer.Rerank(ctx);
        return new ChestTake(taken, victim.Nick);
    }

    private static ChestItem Swap(RoomContext ctx, PlayerState player)
    {
        var other = JustAbove(ctx.State, player);
        if (other is null || other.IsTeacher)
            return Coins(ctx, player);

        (player.Score, other.Score) = (other.Score, player.Score);
        Scorer.Rerank(ctx);
        return new ChestSwap(other.Nick);
    }

    private static void SendInventory(RoomContext ctx, PlayerState player) =>
        ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Inventory(player.Inventory.ToContract()));
}
