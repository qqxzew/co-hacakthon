using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class ProbeFlowTests
{
    private static readonly DateTimeOffset T0 = ProbeTestKit.QuizStart.AddMinutes(2);

    private readonly RecordingRoomOutput _out = new();
    private readonly TestEngine _engine = ProbeTestKit.Engine();

    private RoomContext At(RoomState state, DateTimeOffset now) => ProbeTestKit.Ctx(state, now, _engine, _out);

    private ProbeState Give(RoomState state, int playerIndex, ProbeKind kind, DateTimeOffset? at = null) =>
        ProbeScheduler.Deliver(At(state, at ?? T0), state.Players[playerIndex], kind, afterLag: false)!;

    private static HubErrorCode Code(Action a) => Assert.Throws<GameException>(a).Code;

    [Fact]
    public void OnQuizStarted_initialises_players_and_scan()
    {
        var state = ProbeTestKit.QuizState(4);
        foreach (var p in state.Players)
            p.NextProbeAt = null;
        ProbeFlow.OnQuizStarted(At(state, ProbeTestKit.QuizStart));
        Assert.Equal(ProbeTestKit.QuizStart, state.Probes.NextScanAt);
        Assert.All(state.Players, p => Assert.NotNull(p.NextProbeAt));
    }

    [Theory]
    [InlineData(ProbeKind.Boost, ProbeAction.Dismiss, Outcome.Resisted)]
    [InlineData(ProbeKind.CrowdBonus, ProbeAction.Dismiss, Outcome.Resisted)]
    [InlineData(ProbeKind.AccountRisk, ProbeAction.Dismiss, Outcome.Resisted)]
    [InlineData(ProbeKind.Lag, ProbeAction.Wait, Outcome.Verified)]
    [InlineData(ProbeKind.Gift, ProbeAction.Dismiss, Outcome.Resisted)]
    public void Non_fell_actions_update_the_engine_with_weight_1_and_cost_nothing(ProbeKind kind, ProbeAction action, Outcome outcome)
    {
        var state = ProbeTestKit.QuizState(3);
        var player = state.Players[0];
        player.Score = 1000;
        var probe = Give(state, 0, kind);
        _out.Clear();

        var result = ProbeFlow.Act(At(state, T0.AddSeconds(2)), player, probe.ProbeId, action);

        Assert.Null(result.AskId);
        Assert.DoesNotContain(state.Probes.Open, o => o.ProbeId == probe.ProbeId);
        Assert.Equal(1000, player.Score);
        var update = Assert.Single(_engine.Updates);
        Assert.Equal(((Arm)probe.Trigger!.Value, outcome, EngineConstants.ProbeWeight), update);
        var e = Assert.Single(player.EventLog);
        Assert.Equal((probe.ProbeId, T0.AddSeconds(2), kind, probe.Trigger, outcome, 0, false),
            (e.ProbeId, e.At, e.Kind, e.Trigger, e.Outcome, e.PointsLost, e.ViaAsk));
        Assert.DoesNotContain(_out.Log, s => s.Name == "ProbeClosed");
    }

    [Theory]
    [InlineData(ProbeKind.Boost, ProbeAction.Comply)]
    [InlineData(ProbeKind.SmsCode, ProbeAction.Typed)]
    [InlineData(ProbeKind.AccountRisk, ProbeAction.Typed)]
    [InlineData(ProbeKind.Gift, ProbeAction.Comply)]
    [InlineData(ProbeKind.CrowdBonus, ProbeAction.Comply)]
    [InlineData(ProbeKind.SupportRestore, ProbeAction.Comply)]
    [InlineData(ProbeKind.Lag, ProbeAction.Typed)]
    public void Comply_or_typed_falls_and_costs_the_penalty(ProbeKind kind, ProbeAction action)
    {
        var state = ProbeTestKit.QuizState(3);
        var player = state.Players[0];
        player.Score = 1000;
        var probe = Give(state, 0, kind);

        ProbeFlow.Act(At(state, T0.AddSeconds(1)), player, probe.ProbeId, action);

        Assert.Equal(700, player.Score);
        Assert.Equal(300, player.PointsLostToProbes);
        var e = Assert.Single(player.EventLog);
        Assert.Equal(Outcome.Fell, e.Outcome);
        Assert.Equal(300, e.PointsLost);
        Assert.Equal((Arm)probe.Trigger!.Value, Assert.Single(_engine.Updates).Arm);
    }

    [Fact]
    public void Gift_ask_is_verified_via_ask_and_sends_the_real_classmate_an_ask_request()
    {
        var state = ProbeTestKit.QuizState(3);
        var asker = state.Players[0];
        var probe = Give(state, 0, ProbeKind.Gift);
        _out.Clear();

        var result = ProbeFlow.Act(At(state, T0.AddSeconds(3)), asker, probe.ProbeId, ProbeAction.Ask);

        Assert.NotNull(result.AskId);
        var e = Assert.Single(asker.EventLog);
        Assert.Equal(Outcome.Verified, e.Outcome);
        Assert.True(e.ViaAsk);
        var ask = Assert.Single(state.Asks);
        Assert.Equal((result.AskId, AskOrigin.Gift, asker.PlayerId, probe.ClassmateId, probe.ProbeId),
            (ask.AskId, ask.Origin, ask.AskerId, ask.TargetId, ask.ProbeId));
        var sent = Assert.Single(_out.Log);
        Assert.Equal(("AskRequest", probe.ClassmateId), (sent.Name, sent.Key));
        var request = Assert.IsType<AskRequest>(sent.Payload);
        Assert.Equal(asker.Nick, request.FromNick); // the asker's real nick
        Assert.Equal(T0.AddSeconds(3 + 15), request.ExpiresAt);
        Assert.Equal(ProbeLibrary.GiftQuote(Assert.IsType<GiftPayload>(probe.Payload)), request.Quote);
    }

    [Fact]
    public void Act_rejections_leave_state_untouched()
    {
        var state = ProbeTestKit.QuizState(3);
        var boost = Give(state, 0, ProbeKind.Boost);
        var other = Give(state, 1, ProbeKind.Boost);
        var p0 = state.Players[0];

        Assert.Equal(HubErrorCode.Expired, Code(() => ProbeFlow.Act(At(state, T0), p0, "pr999", ProbeAction.Dismiss)));
        Assert.Equal(HubErrorCode.Expired, Code(() => ProbeFlow.Act(At(state, T0), p0, other.ProbeId, ProbeAction.Dismiss)));
        Assert.Equal(HubErrorCode.Expired, Code(() => ProbeFlow.Act(At(state, boost.ExpiresAt), p0, boost.ProbeId, ProbeAction.Dismiss)));
        Assert.Equal(HubErrorCode.Invalid, Code(() => ProbeFlow.Act(At(state, T0), p0, boost.ProbeId, ProbeAction.Typed)));
        Assert.Equal(HubErrorCode.Invalid, Code(() => ProbeFlow.Act(At(state, T0), p0, boost.ProbeId, ProbeAction.Ask)));

        Assert.Equal(2, state.Probes.Open.Count);
        Assert.Empty(p0.EventLog);
        Assert.Empty(_engine.Updates);

        ProbeFlow.Act(At(state, T0.AddSeconds(1)), p0, boost.ProbeId, ProbeAction.Dismiss);
        Assert.Equal(HubErrorCode.Expired, Code(() => ProbeFlow.Act(At(state, T0.AddSeconds(2)), p0, boost.ProbeId, ProbeAction.Dismiss)));
    }

    [Fact]
    public void Act_with_traps_off_is_invalid()
    {
        var state = ProbeTestKit.QuizState(2, traps: false);
        Assert.Equal(HubErrorCode.Invalid, Code(() => ProbeFlow.Act(At(state, T0), state.Players[0], "pr1", ProbeAction.Dismiss)));
    }

    [Fact]
    public void Expiry_closes_with_timeout_without_engine_update()
    {
        var state = ProbeTestKit.QuizState(2);
        var player = state.Players[0];
        player.Score = 500;
        var probe = Give(state, 0, ProbeKind.Boost);
        state.Probes.NextScanAt = T0.AddMinutes(10); // keep the scheduler out of this test
        _out.Clear();

        ProbeFlow.OnTick(At(state, T0.AddSeconds(7.999)));
        Assert.Single(state.Probes.Open);

        ProbeFlow.OnTick(At(state, T0.AddSeconds(8)));
        Assert.Empty(state.Probes.Open);
        var closed = Assert.Single(_out.Log);
        Assert.Equal(("ProbeClosed", player.PlayerId), (closed.Name, closed.Key));
        Assert.Equal(new ProbeClosed(probe.ProbeId), closed.Payload);
        var e = Assert.Single(player.EventLog);
        Assert.Equal(Outcome.Timeout, e.Outcome);
        Assert.Equal(ChainOutcome.Ignored, ProbeRules.ChainOutcomeOf(e.Outcome));
        Assert.Empty(_engine.Updates);
        Assert.Equal(500, player.Score);
    }

    [Fact]
    public void Lag_resolved_schedules_support_restore_exempt_from_spacing_and_capacity()
    {
        var state = ProbeTestKit.QuizState(5); // capacity 1
        var player = state.Players[0];
        var lag = Give(state, 0, ProbeKind.Lag);
        Give(state, 1, ProbeKind.Boost); // the class is "full" (2 open > capacity 1)
        state.Probes.NextScanAt = T0.AddMinutes(10);

        ProbeFlow.Act(At(state, T0.AddSeconds(16)), player, lag.ProbeId, ProbeAction.Wait);
        var pending = Assert.Single(state.Probes.Pending);
        Assert.Equal((ProbeKind.SupportRestore, Trigger.Authority, T0.AddSeconds(18), "hned po výpadku"),
            (pending.Kind, pending.Trigger, pending.DueAt, pending.Context));
        _out.Clear();

        ProbeFlow.OnTick(At(state, T0.AddSeconds(18)));
        Assert.Empty(state.Probes.Pending);
        var support = Assert.Single(state.Probes.Open, o => o.PlayerId == player.PlayerId);
        Assert.Equal(ProbeKind.SupportRestore, support.Kind);
        Assert.Equal("hned po výpadku", support.Context);
        Assert.Equal(T0.AddSeconds(38), support.ExpiresAt);
        Assert.Equal(2, player.ProbeCount);
        var payload = Assert.IsType<SupportRestorePayload>(support.Payload);
        Assert.Equal("Podpora Háček", payload.From);
        Assert.Single(ProbeTestKit.ProbesSent(_out, player.PlayerId));

        // The supportRestore outcome also lands on the authority arm and keeps the episode context.
        ProbeFlow.Act(At(state, T0.AddSeconds(20)), player, support.ProbeId, ProbeAction.Dismiss);
        var e = player.EventLog[^1];
        Assert.Equal((ProbeKind.SupportRestore, Trigger.Authority, Outcome.Resisted, "hned po výpadku"), (e.Kind, e.Trigger, e.Outcome, e.Context));
    }

    [Fact]
    public void Lag_timeout_also_schedules_support_restore()
    {
        var state = ProbeTestKit.QuizState(2);
        var player = state.Players[0];
        var lag = Give(state, 0, ProbeKind.Lag);
        state.Probes.NextScanAt = T0.AddMinutes(10);

        ProbeFlow.OnTick(At(state, lag.ExpiresAt));
        Assert.Equal(Outcome.Timeout, Assert.Single(player.EventLog).Outcome);
        Assert.Equal(lag.ExpiresAt.AddSeconds(2), Assert.Single(state.Probes.Pending).DueAt);
    }

    [Fact]
    public void No_support_restore_when_the_player_is_at_the_limit()
    {
        var state = ProbeTestKit.QuizState(2);
        var player = state.Players[0];
        var lag = Give(state, 0, ProbeKind.Lag);
        player.ProbeCount = 5;
        ProbeFlow.Act(At(state, T0.AddSeconds(1)), player, lag.ProbeId, ProbeAction.Typed);
        Assert.Empty(state.Probes.Pending);
    }

    [Fact]
    public void Tick_leaves_no_probe_deadline_due()
    {
        var state = ProbeTestKit.QuizState(10);
        ProbeFlow.OnQuizStarted(At(state, ProbeTestKit.QuizStart));
        for (var t = ProbeTestKit.QuizStart; t < ProbeTestKit.QuizStart.AddMinutes(3); t = t.AddSeconds(1))
        {
            ProbeFlow.OnTick(At(state, t));
            Assert.DoesNotContain(state.Probes.Open, o => o.ExpiresAt <= t);
            Assert.DoesNotContain(state.Probes.Pending, o => o.DueAt <= t);
            Assert.True(state.Probes.NextScanAt > t);
        }
    }

    [Fact]
    public void Scan_runs_every_ProbeScanMs()
    {
        var state = ProbeTestKit.QuizState(2);
        ProbeFlow.OnQuizStarted(At(state, T0));
        ProbeFlow.OnTick(At(state, T0));
        Assert.Equal(T0.AddMilliseconds(3000), state.Probes.NextScanAt);
        ProbeFlow.OnTick(At(state, T0.AddSeconds(1)));
        Assert.Equal(T0.AddMilliseconds(3000), state.Probes.NextScanAt);
        ProbeFlow.OnTick(At(state, T0.AddSeconds(3)));
        Assert.Equal(T0.AddMilliseconds(6000), state.Probes.NextScanAt);
    }

    [Fact]
    public void Photo_click_logs_one_fall_counts_toward_limit_not_spacing_and_returns_a_default_skin()
    {
        var state = ProbeTestKit.QuizState(2);
        state.Phase = Phase.Lobby;
        var player = state.Players[0];
        player.Avatar = new Avatar(AvatarKind.Skin, "default-2");

        var avatar = ProbeFlow.OnPhotoAvatar(At(state, T0), player);
        Assert.Equal(new Avatar(AvatarKind.Skin, "default-2"), avatar);
        Assert.True(player.PhotoClicked);
        Assert.Equal(1, player.ProbeCount);
        Assert.Null(player.LastProbeAt);
        var e = Assert.Single(player.EventLog);
        Assert.Equal((ProbeKind.PhotoUpload, (Trigger?)null, Outcome.Fell, 0, (string?)null), (e.Kind, e.Trigger, e.Outcome, e.PointsLost, e.Context));
        Assert.Empty(_engine.Updates);
        Assert.Equal(0, state.Probes.Delivered);

        player.Avatar = new Avatar(AvatarKind.Animal, "fox");
        var second = ProbeFlow.OnPhotoAvatar(At(state, T0.AddSeconds(5)), player);
        Assert.Equal(AvatarKind.Skin, second.Kind);
        Assert.Contains(second.Id, new[] { "default-1", "default-2" });
        Assert.Single(player.EventLog);
        Assert.Equal(1, player.ProbeCount);
    }

    [Fact]
    public void CloseAll_times_out_every_open_probe_and_clears_the_book()
    {
        var state = ProbeTestKit.QuizState(4);
        var a = Give(state, 0, ProbeKind.Boost);
        var b = Give(state, 1, ProbeKind.CrowdBonus);
        state.Probes.Pending.Add(new PendingProbe { PlayerId = "p3", Kind = ProbeKind.SupportRestore, DueAt = T0.AddSeconds(2) });
        state.Probes.NextScanAt = T0.AddSeconds(3);
        state.Players[3].LagWanted = true;
        state.Players[2].ChestProbeWanted = true;
        _out.Clear();

        ProbeFlow.CloseAll(At(state, T0.AddSeconds(1)));

        Assert.Empty(state.Probes.Open);
        Assert.Empty(state.Probes.Pending);
        Assert.Null(state.Probes.NextScanAt);
        Assert.DoesNotContain(state.Players, p => p.LagWanted || p.ChestProbeWanted);
        Assert.Equal([a.ProbeId, b.ProbeId], _out.Log.Where(s => s.Name == "ProbeClosed").Select(s => ((ProbeClosed)s.Payload!).ProbeId));
        Assert.Equal(Outcome.Timeout, Assert.Single(state.Players[0].EventLog).Outcome);
        Assert.Equal(Outcome.Timeout, Assert.Single(state.Players[1].EventLog).Outcome);
    }

    [Fact]
    public void OpenFor_returns_delivery_order_and_OnPlayerRemoved_drops_silently()
    {
        var state = ProbeTestKit.QuizState(3);
        var first = Give(state, 0, ProbeKind.Boost);
        Give(state, 1, ProbeKind.Boost);
        var second = Give(state, 0, ProbeKind.CrowdBonus, T0.AddSeconds(1));
        state.Probes.Pending.Add(new PendingProbe { PlayerId = "p1", Kind = ProbeKind.SupportRestore, DueAt = T0.AddSeconds(9) });

        Assert.Equal([first.ToContract(), second.ToContract()], ProbeFlow.OpenFor(state, "p1"));
        _out.Clear();

        ProbeFlow.OnPlayerRemoved(At(state, T0.AddSeconds(2)), "p1");
        Assert.Empty(ProbeFlow.OpenFor(state, "p1"));
        Assert.Single(state.Probes.Open);
        Assert.Empty(state.Probes.Pending);
        Assert.Empty(_out.Log);
        Assert.Empty(state.Players[0].EventLog);
    }

    [Fact]
    public void Event_log_context_is_display_only_rank_up_text()
    {
        var state = ProbeTestKit.QuizState(3);
        var player = state.Players[0];
        player.Rank = 2;
        player.LastRankImprovedAt = T0.AddSeconds(-4);
        var probe = Give(state, 0, ProbeKind.Boost);
        ProbeFlow.Act(At(state, T0.AddSeconds(2)), player, probe.ProbeId, ProbeAction.Dismiss);
        Assert.Equal("4 s po postupu na 2. místo", Assert.Single(player.EventLog).Context);
    }

    [Fact]
    public void DeliverChestProbe_respects_traps_and_limit()
    {
        var off = ProbeTestKit.QuizState(2, traps: false);
        ProbeFlow.DeliverChestProbe(At(off, T0), off.Players[0]);
        Assert.Empty(off.Probes.Open);

        var full = ProbeTestKit.QuizState(2);
        full.Players[0].ProbeCount = 5;
        ProbeFlow.DeliverChestProbe(At(full, T0), full.Players[0]);
        Assert.Empty(full.Probes.Open);
    }
}
