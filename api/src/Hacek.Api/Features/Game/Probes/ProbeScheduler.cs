// Owner: probes.

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Probes;

/// <summary>Who gets which probe when. Constraints (api/CLAUDE.md): ≤ MaxProbesPerPlayer per player (photo
/// counts), ≤ MaxProbeShare of players inside an open probe (min 1), ≥ ProbeSpacingSeconds between a player's
/// probes (supportRestore after lag exempt; photo exempt), prefer players within RankUpWindowSeconds after a
/// rank-up, lag in batches of 2–3. Only in quiz, Step ∈ {RoundOpen (before EndsAt − 10 s), Results, Gap}.</summary>
public static class ProbeScheduler
{
    /// <summary>No new probe in the last seconds of an open round (the kid is busy answering).</summary>
    public const int RoundTailSeconds = 10;

    /// <summary>Initial stagger after quiz start (and for late joiners after their first scan): U(30, 90) s.</summary>
    public const int FirstProbeMinMs = 30_000;
    public const int FirstProbeMaxMs = 90_000;

    /// <summary>After a delivery: NextProbeAt = Now + spacing + U(0, 30) s.</summary>
    public const int NextProbeJitterMaxMs = 30_000;

    /// <summary>A lone lag candidate that waited this long is batched with another eligible player.</summary>
    public const int LagPartnerAfterSeconds = 20;

    /// <summary>A lone lag candidate that waited this long with nobody to batch with is lagged alone (so the
    /// authority arm is never starved in a room where no partner becomes eligible).</summary>
    public const int LagSoloAfterSeconds = 60;

    public const int LagBatchMax = 3;

    /// <summary>One scheduling pass at ctx.Now. For each eligible player whose NextProbeAt ≤ Now: arm =
    /// ctx.Engine.Pick; reward → ChestProbeWanted; authority → LagWanted (fired as a batch); others → deliver now.
    /// <paramref name="preferred"/> (players whose rank just improved) go first.</summary>
    public static void Run(RoomContext ctx, IReadOnlyList<string>? preferred = null)
    {
        var s = ctx.State;
        if (!s.Settings.TrapsEnabled || s.Phase != Phase.Quiz || s.Pause.IsPaused)
            return;

        InitLateJoiners(ctx);
        if (!InProbeWindow(ctx))
            return;

        // Capacity counts every player inside a probe or holding a slot for one: open, pending follow-up,
        // armed chest, reserved chest pick, waiting lag pick. Each new pick takes a slot, so even reserved probes
        // never push the class over MaxProbeShare when they fire.
        var maxOpen = MaxOpen(ctx);
        var capacity = maxOpen - Occupied(s).Count;

        // Laggers already waiting go first (they were picked in an earlier pass and hold their slots).
        // At most one lag batch per pass, so "2–3 at once" holds.
        var lagFired = FireLagBatch(ctx, ref capacity, maxOpen, preferred);

        ClassStats? cls = null;
        foreach (var player in capacity > 0 ? Candidates(ctx, preferred) : [])
        {
            if (capacity <= 0)
                break;
            cls ??= ctx.ClassStats();
            var trigger = (Trigger)ctx.Engine.Pick(player.Arms, cls, ctx.Rng);
            capacity--;
            switch (trigger)
            {
                case Trigger.Reward:
                    // Delivered when the next chest opens ("Swap s TOP 1"); Chests.MaybeOffer reads the flag.
                    player.ChestProbeWanted = true;
                    break;
                case Trigger.Authority:
                    // Waits for a lag batch. NextProbeAt now marks when the player started waiting.
                    player.LagWanted = true;
                    player.NextProbeAt = ctx.Now;
                    break;
                default:
                    Deliver(ctx, player, ProbeRules.KindFor(trigger), afterLag: false);
                    break;
            }
        }

        if (!lagFired)
            FireLagBatch(ctx, ref capacity, maxOpen, preferred);
    }

    /// <summary>Initial NextProbeAt per player at quiz start (staggered: quizStart + 30–90 s, seeded).</summary>
    public static void InitPlayers(RoomContext ctx)
    {
        var start = ctx.State.Quiz.StartedAt ?? ctx.Now;
        foreach (var p in ctx.State.Players)
            p.NextProbeAt = start + FirstDelay(ctx);
    }

    /// <summary>
    /// Builds and sends one probe now (no scheduling checks except the per-player limit): id, payload, expiry,
    /// display-only context, counters, NextProbeAt, Probe event. A gift that can't be built (nobody else in the
    /// room) becomes a crowdBonus. Returns null when nothing was delivered.
    /// </summary>
    public static ProbeState? Deliver(RoomContext ctx, PlayerState player, ProbeKind kind, bool afterLag)
    {
        var s = ctx.State;
        if (player.ProbeCount >= ctx.Options.MaxProbesPerPlayer)
            return null;

        var payload = ProbeLibrary.Build(ctx, kind, player, out var classmateId);
        if (payload is null && kind == ProbeKind.Gift)
        {
            kind = ProbeKind.CrowdBonus;
            payload = ProbeLibrary.Build(ctx, kind, player, out classmateId);
        }
        if (payload is null)
            return null;

        var spinnerMs = payload is LagPayload lag ? lag.SpinnerMs : 0;
        var probe = new ProbeState
        {
            ProbeId = ctx.NewProbeId(),
            PlayerId = player.PlayerId,
            Kind = kind,
            Trigger = ProbeRules.TriggerFor(kind),
            DeliveredAt = ctx.Now,
            ExpiresAt = ctx.Now + ProbeRules.Lifetime(kind, spinnerMs, ctx.Options),
            Payload = payload,
            Context = ProbeContextText.For(ctx, player, afterLag),
            ClassmateId = classmateId,
        };
        s.Probes.Open.Add(probe);

        player.ProbeCount++;
        player.LastProbeAt = ctx.Now;
        player.NextProbeAt = ctx.Now
            + TimeSpan.FromSeconds(ctx.Options.ProbeSpacingSeconds)
            + TimeSpan.FromMilliseconds(ctx.Rng.Next(0, NextProbeJitterMaxMs + 1));
        if (kind == ProbeKind.Lag)
            player.LagWanted = false;
        if (payload is GiftPayload gift && classmateId is not null && s.FindPlayer(classmateId) is { } classmate)
            player.GiftLookalike = new LookalikeRecord { Original = classmate.Nick, Fake = gift.FromNick };

        s.Probes.Delivered++;
        ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Probe(probe.ToContract()));
        return probe;
    }

    /// <summary>max(1, ⌊MaxProbeShare · players⌋): how many players may be inside a probe at once.</summary>
    public static int MaxOpen(RoomContext ctx) =>
        Math.Max(1, (int)Math.Floor(ctx.Options.MaxProbeShare * ctx.State.Players.Count));

    /// <summary>Probes may start only in RoundOpen (after unlock, ≥ 10 s before EndsAt), Results or Gap.</summary>
    public static bool InProbeWindow(RoomContext ctx)
    {
        var q = ctx.State.Quiz;
        return q.Step switch
        {
            QuizStep.RoundOpen => q.Current is { Ended: false } round
                                  && ctx.Now >= round.UnlockAt
                                  && ctx.Now <= round.EndsAt - TimeSpan.FromSeconds(RoundTailSeconds),
            QuizStep.Results or QuizStep.Gap => true,
            _ => false,
        };
    }

    /// <summary>Players inside a probe or holding a slot for one (see <see cref="Run"/>).</summary>
    public static HashSet<string> Occupied(RoomState s)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        ids.UnionWith(s.Probes.Open.Select(p => p.PlayerId));
        ids.UnionWith(s.Probes.Pending.Select(p => p.PlayerId));
        ids.UnionWith(s.Chests.Where(c => c.ProbeArmed).Select(c => c.PlayerId));
        ids.UnionWith(s.Players.Where(p => p.ChestProbeWanted || p.LagWanted).Select(p => p.PlayerId));
        return ids;
    }

    private static TimeSpan FirstDelay(RoomContext ctx) =>
        TimeSpan.FromMilliseconds(ctx.Rng.Next(FirstProbeMinMs, FirstProbeMaxMs + 1));

    private static void InitLateJoiners(RoomContext ctx)
    {
        foreach (var p in ctx.State.Players)
            if (p.NextProbeAt is null)
                p.NextProbeAt = ctx.Now + FirstDelay(ctx);
    }

    private static bool Busy(RoomState s, PlayerState p) =>
        s.Probes.Open.Exists(o => o.PlayerId == p.PlayerId)
        || s.Probes.Pending.Exists(o => o.PlayerId == p.PlayerId)
        || s.Chests.Exists(c => c.ProbeArmed && c.PlayerId == p.PlayerId);

    private static bool SpacingOk(RoomContext ctx, PlayerState p) =>
        p.LastProbeAt is not { } last || ctx.Now - last >= TimeSpan.FromSeconds(ctx.Options.ProbeSpacingSeconds);

    /// <summary>Free for a fresh engine pick: under the limit, nothing open/pending/reserved, due, spaced.</summary>
    private static bool IsEligible(RoomContext ctx, PlayerState p) =>
        p.ProbeCount < ctx.Options.MaxProbesPerPlayer
        && !p.ChestProbeWanted
        && !p.LagWanted
        && !Busy(ctx.State, p)
        && p.NextProbeAt is { } next && next <= ctx.Now
        && SpacingOk(ctx, p);

    /// <summary>A lag pick that can be fired now.</summary>
    private static bool LagReady(RoomContext ctx, PlayerState p) =>
        p.LagWanted
        && p.ProbeCount < ctx.Options.MaxProbesPerPlayer
        && !Busy(ctx.State, p)
        && SpacingOk(ctx, p);

    /// <summary>Eligible players: rank-improved (preferred or within RankUpWindowSeconds, most recent first), then
    /// by NextProbeAt; ties broken by the room RNG.</summary>
    private static List<PlayerState> Candidates(RoomContext ctx, IReadOnlyList<string>? preferred)
    {
        var eligible = ctx.State.Players.Where(p => IsEligible(ctx, p)).ToList();
        if (eligible.Count <= 1)
            return eligible;

        var tie = eligible.ToDictionary(p => p.PlayerId, _ => ctx.Rng.NextDouble());
        bool RankedUp(PlayerState p) =>
            (preferred?.Contains(p.PlayerId) ?? false) || ProbeContextText.IsRecentRankUp(ctx, p);

        return
        [
            .. eligible
                .OrderBy(p => RankedUp(p) ? 0 : 1)
                .ThenByDescending(p => RankedUp(p) ? p.LastRankImprovedAt ?? DateTimeOffset.MinValue : DateTimeOffset.MinValue)
                .ThenBy(p => p.NextProbeAt)
                .ThenBy(p => tie[p.PlayerId]),
        ];
    }

    /// <summary>Lag 2–3 waiting players at once (they already hold their slots). A lone lagger is batched with
    /// another eligible player after <see cref="LagPartnerAfterSeconds"/> when a free slot exists, or lagged alone
    /// after <see cref="LagSoloAfterSeconds"/>. In rooms where the 20 % rule never allows two players at once
    /// (fewer than 10 players) lag goes out alone. Returns whether a batch went out.</summary>
    private static bool FireLagBatch(RoomContext ctx, ref int capacity, int maxOpen, IReadOnlyList<string>? preferred)
    {
        var laggers = ctx.State.Players
            .Where(p => LagReady(ctx, p))
            .OrderBy(p => p.NextProbeAt ?? ctx.Now)
            .ToList();
        if (laggers.Count == 0)
            return false;

        List<PlayerState> batch;
        if (maxOpen < 2)
        {
            batch = [laggers[0]];
        }
        else if (laggers.Count >= 2)
        {
            batch = [.. laggers.Take(LagBatchMax)];
        }
        else
        {
            var lone = laggers[0];
            var waited = ctx.Now - (lone.NextProbeAt ?? ctx.Now);
            var partner = capacity >= 1 && waited >= TimeSpan.FromSeconds(LagPartnerAfterSeconds)
                ? Candidates(ctx, preferred).FirstOrDefault(AuthorityAllowed)
                : null;
            if (partner is not null)
            {
                capacity--;
                RecordPick(partner.Arms, Arm.Authority);
                batch = [lone, partner];
            }
            else if (waited >= TimeSpan.FromSeconds(LagSoloAfterSeconds))
            {
                batch = [lone];
            }
            else
            {
                return false;
            }
        }

        foreach (var p in batch)
            Deliver(ctx, p, ProbeKind.Lag, afterLag: false);
        return true;
    }

    /// <summary>The engine's "not the same arm 3× in a row" rule holds for a lag partner too.</summary>
    private static bool AuthorityAllowed(PlayerState p)
    {
        var last = p.Arms.LastPicks;
        return last.Count < EngineConstants.MaxSameArmInRow
               || last.Skip(last.Count - EngineConstants.MaxSameArmInRow).Any(a => a != Arm.Authority);
    }

    /// <summary>A lag partner gets an authority probe the engine did not pick this pass: record it as the
    /// player's latest pick (same trimming as IEngine.Pick) so the 3×-in-a-row rule and later picks see it.</summary>
    internal static void RecordPick(PlayerArms arms, Arm arm)
    {
        arms.LastPicks.Add(arm);
        var excess = arms.LastPicks.Count - EngineConstants.MaxSameArmInRow;
        if (excess > 0)
            arms.LastPicks.RemoveRange(0, excess);
    }
}
