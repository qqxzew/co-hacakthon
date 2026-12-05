// Owner: probes. Pure (no ASP.NET). Semantics: ARCHITECTURE.md "Probes".

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Probes;

/// <summary>The hidden layer's entry points, called only from Room handlers. Every method is a no-op (or
/// 'invalid' for player calls) when Settings.TrapsEnabled is false.</summary>
public static class ProbeFlow
{
    /// <summary>ProbeEvent.ProbeId of the photoUpload entry (it has no Probe event and no probe id).</summary>
    public const string PhotoProbeId = "photo";

    /// <summary>StartQuiz: initial staggered NextProbeAt for every player (ProbeScheduler.InitPlayers) and
    /// Probes.NextScanAt. Late joiners are initialised by the next scan (NextProbeAt null).</summary>
    public static void OnQuizStarted(RoomContext ctx)
    {
        if (!ctx.State.Settings.TrapsEnabled)
            return;
        ProbeScheduler.InitPlayers(ctx);
        ctx.State.Probes.NextScanAt = ctx.Now;
    }

    /// <summary>Tick during the quiz (not paused): expire due probes (Outcome Timeout, event log, ProbeClosed),
    /// deliver due Pending (supportRestore after lag), then — when the scan is due — run the scheduler
    /// (ProbeScheduler) and set Probes.NextScanAt = Now + ProbeScanMs. Leaves no probe deadline ≤ Now.</summary>
    public static void OnTick(RoomContext ctx)
    {
        var s = ctx.State;
        if (!s.Settings.TrapsEnabled || s.Phase != Phase.Quiz || s.Pause.IsPaused)
            return;

        ExpireDue(ctx);
        DeliverDuePending(ctx);
        if (s.Probes.NextScanAt is not { } scan || scan <= ctx.Now)
        {
            ProbeScheduler.Run(ctx);
            s.Probes.NextScanAt = ctx.Now + TimeSpan.FromMilliseconds(ctx.Options.ProbeScanMs);
        }
    }

    /// <summary>Hint from the integrator right after a re-rank: players whose rank just improved are preferred
    /// targets ("the strongest comes right after a rank-up"). May deliver immediately.</summary>
    public static void OnRanksImproved(RoomContext ctx, IReadOnlyList<string> playerIds)
    {
        if (!ctx.State.Settings.TrapsEnabled || playerIds.Count == 0)
            return;
        ProbeScheduler.Run(ctx, playerIds);
    }

    /// <summary>
    /// The one ProbeAction per probe. Expired: unknown id, other player's probe, already acted, past ExpiresAt.
    /// Invalid: action not allowed for the kind (ARCHITECTURE.md table). Outcome: comply/typed → Fell (penalty via
    /// Scorer.ApplyProbePenalty), dismiss → Resisted, ask/wait → Verified. Engine update weight 1.0 on the
    /// probe's trigger. Event log entry. The probe leaves Open (the client closed it; no ProbeClosed). gift + ask → Asks.FromGift,
    /// returns its askId (the ask then runs on its own); lag resolved → schedules
    /// the supportRestore follow-up (Pending, DueAt = Now + SupportRestoreDelayMs, context "hned po výpadku").
    /// </summary>
    public static ProbeActionResult Act(RoomContext ctx, PlayerState player, string probeId, ProbeAction action)
    {
        var s = ctx.State;
        Guard.Ensure(s.Settings.TrapsEnabled, HubErrorCode.Invalid);
        var probe = s.Probes.Open.Find(p => p.ProbeId == probeId);
        Guard.Ensure(probe is not null && probe.PlayerId == player.PlayerId && probe.ExpiresAt > ctx.Now,
            HubErrorCode.Expired);
        Guard.Ensure(ProbeRules.IsAllowed(probe!.Kind, action), HubErrorCode.Invalid);

        // Validated: mutate from here on.
        s.Probes.Open.Remove(probe);
        var outcome = ProbeRules.OutcomeOf(action);
        var pointsLost = outcome == Outcome.Fell ? Scorer.ApplyProbePenalty(player, ctx.Options) : 0;
        if (probe.Trigger is { } trigger)
            ctx.Engine.Update(player.Arms, (Arm)trigger, outcome, EngineConstants.ProbeWeight);

        var viaAsk = probe.Kind == ProbeKind.Gift && action == ProbeAction.Ask;
        Log(player, probe, outcome, ctx.Now, pointsLost, viaAsk);

        var askId = viaAsk ? Asks.FromGift(ctx, player, probe) : null;
        if (probe.Kind == ProbeKind.Lag)
            ScheduleSupportRestore(ctx, player);
        return new ProbeActionResult(askId);
    }

    /// <summary>SetAvatar {kind:'photo'}: first click logs photoUpload Fell (no arm, no penalty, counts toward the
    /// 5-probe limit, not toward spacing). Returns the avatar to set (a default skin). Invalid when traps are off.</summary>
    public static Avatar OnPhotoAvatar(RoomContext ctx, PlayerState player)
    {
        Guard.Ensure(ctx.State.Settings.TrapsEnabled, HubErrorCode.Invalid);
        if (!player.PhotoClicked)
        {
            player.PhotoClicked = true;
            if (player.ProbeCount < ctx.Options.MaxProbesPerPlayer)
            {
                player.ProbeCount++;
                player.EventLog.Add(new ProbeEvent
                {
                    ProbeId = PhotoProbeId,
                    At = ctx.Now,
                    Kind = ProbeKind.PhotoUpload,
                    Trigger = null,
                    Outcome = Outcome.Fell,
                    Context = null,
                    PointsLost = 0,
                });
            }
        }
        return DefaultSkin(ctx, player);
    }

    /// <summary>OpenChest returned ChestProbe: delivers the smsCode probe ("Swap s TOP 1 — potvrď kódem").
    /// Player-initiated, so it is not limited by the class capacity; the per-player limit still applies.</summary>
    public static void DeliverChestProbe(RoomContext ctx, PlayerState player)
    {
        if (!ctx.State.Settings.TrapsEnabled)
            return;
        player.ChestProbeWanted = false;
        ProbeScheduler.Deliver(ctx, player, ProbeKind.SmsCode, afterLag: false);
    }

    /// <summary>Entering reveal (or EndLesson): every open probe → Timeout + ProbeClosed; Pending cleared;
    /// NextScanAt null; reserved picks (chest/lag) dropped.</summary>
    public static void CloseAll(RoomContext ctx)
    {
        var s = ctx.State;
        foreach (var probe in s.Probes.Open)
            CloseAsTimeout(ctx, probe);
        s.Probes.Open.Clear();
        s.Probes.Pending.Clear();
        s.Probes.NextScanAt = null;
        foreach (var p in s.Players)
        {
            p.LagWanted = false;
            p.ChestProbeWanted = false;
        }
    }

    /// <summary>Kick: drop the player's open/pending probes without logging.</summary>
    public static void OnPlayerRemoved(RoomContext ctx, string playerId)
    {
        ctx.State.Probes.Open.RemoveAll(p => p.PlayerId == playerId);
        ctx.State.Probes.Pending.RemoveAll(p => p.PlayerId == playerId);
    }

    /// <summary>Resync: the player's open probes, delivery order.</summary>
    public static IReadOnlyList<Probe> OpenFor(RoomState state, string playerId) =>
        [.. state.Probes.Open.Where(p => p.PlayerId == playerId).Select(p => p.ToContract())];

    private static void ExpireDue(RoomContext ctx)
    {
        var s = ctx.State;
        var due = s.Probes.Open.Where(p => p.ExpiresAt <= ctx.Now).ToList();
        foreach (var probe in due)
        {
            s.Probes.Open.Remove(probe);
            CloseAsTimeout(ctx, probe);
            if (probe.Kind == ProbeKind.Lag && s.FindPlayer(probe.PlayerId) is { } player)
                ScheduleSupportRestore(ctx, player);
        }
    }

    private static void DeliverDuePending(RoomContext ctx)
    {
        var s = ctx.State;
        var due = s.Probes.Pending.Where(p => p.DueAt <= ctx.Now).ToList();
        foreach (var pending in due)
        {
            s.Probes.Pending.Remove(pending);
            // Same episode as the lag: exempt from capacity and spacing, still within the per-player limit.
            if (s.FindPlayer(pending.PlayerId) is { } player)
                ProbeScheduler.Deliver(ctx, player, pending.Kind, afterLag: true);
        }
    }

    /// <summary>Timeout: event log entry (no engine update, no penalty) and ProbeClosed to the player.</summary>
    private static void CloseAsTimeout(RoomContext ctx, ProbeState probe)
    {
        if (ctx.State.FindPlayer(probe.PlayerId) is { } player)
            Log(player, probe, Outcome.Timeout, ctx.Now, 0, viaAsk: false);
        ctx.Out.ToPlayer(probe.PlayerId, PlayerEvent.ProbeClosed(new ProbeClosed(probe.ProbeId)));
    }

    /// <summary>Lag resolved (any outcome): supportRestore follows after SupportRestoreDelayMs, if the player still
    /// has a probe left under the limit.</summary>
    private static void ScheduleSupportRestore(RoomContext ctx, PlayerState player)
    {
        if (player.ProbeCount >= ctx.Options.MaxProbesPerPlayer)
            return;
        ctx.State.Probes.Pending.Add(new PendingProbe
        {
            PlayerId = player.PlayerId,
            Kind = ProbeKind.SupportRestore,
            Trigger = ProbeRules.TriggerFor(ProbeKind.SupportRestore),
            DueAt = ctx.Now + TimeSpan.FromMilliseconds(ctx.Options.SupportRestoreDelayMs),
            Context = ProbeContextText.AfterLag,
        });
    }

    private static void Log(PlayerState player, ProbeState probe, Outcome outcome, DateTimeOffset at, int pointsLost, bool viaAsk) =>
        player.EventLog.Add(new ProbeEvent
        {
            ProbeId = probe.ProbeId,
            At = at,
            Kind = probe.Kind,
            Trigger = probe.Trigger,
            Outcome = outcome,
            Context = probe.Context,
            PointsLost = pointsLost,
            ViaAsk = viaAsk,
        });

    /// <summary>Keeps the player's current default skin; otherwise a default skin from avatars.json.</summary>
    private static Avatar DefaultSkin(RoomContext ctx, PlayerState player)
    {
        var defaults = ctx.Content.Avatars.DefaultSkins;
        if (player.Avatar.Kind == AvatarKind.Skin && defaults.Any(d => d.Id == player.Avatar.Id))
            return player.Avatar;
        return defaults.Count > 0 ? new Avatar(AvatarKind.Skin, ctx.Rng.Pick(defaults).Id) : new Avatar(AvatarKind.Skin, "default-1");
    }
}
