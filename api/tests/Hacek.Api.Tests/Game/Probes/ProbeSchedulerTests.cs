using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class ProbeSchedulerTests
{
    private static readonly DateTimeOffset T0 = ProbeTestKit.QuizStart.AddMinutes(2);

    [Fact]
    public void InitPlayers_staggers_first_probe_30_to_90_s_after_quiz_start_deterministically()
    {
        DateTimeOffset?[] Run()
        {
            var state = ProbeTestKit.QuizState(12);
            var ctx = ProbeTestKit.Ctx(state, ProbeTestKit.QuizStart, ProbeTestKit.Engine(), new RecordingRoomOutput());
            ProbeScheduler.InitPlayers(ctx);
            return [.. state.Players.Select(p => p.NextProbeAt)];
        }

        var first = Run();
        foreach (var at in first)
            Assert.InRange(at!.Value, ProbeTestKit.QuizStart.AddSeconds(30), ProbeTestKit.QuizStart.AddSeconds(90));
        Assert.True(first.Distinct().Count() > 6, "staggered");
        Assert.Equal(first, Run());
    }

    [Theory]
    [InlineData(20, 4)]
    [InlineData(12, 2)]
    [InlineData(9, 1)]
    [InlineData(3, 1)]
    public void At_most_20_percent_of_players_inside_a_probe(int players, int expected)
    {
        var state = ProbeTestKit.QuizState(players);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal(expected, ProbeTestKit.ProbesSent(output).Count);
        Assert.Equal(expected, state.Probes.Open.Count);
        Assert.Equal(expected, state.Probes.Delivered);

        // A second pass while those probes are open delivers nothing more.
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(1), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal(expected, state.Probes.Open.Count);
    }

    [Fact]
    public void Delivery_sets_counters_expiry_and_next_probe_time()
    {
        var state = ProbeTestKit.QuizState(1);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));

        var p = state.Players[0];
        var probe = Assert.Single(state.Probes.Open);
        Assert.Equal("pr1", probe.ProbeId);
        Assert.Equal(ProbeKind.Boost, probe.Kind);
        Assert.Equal(Trigger.Urgency, probe.Trigger);
        Assert.Equal(T0.AddSeconds(8), probe.ExpiresAt);
        Assert.Equal(1, p.ProbeCount);
        Assert.Equal(T0, p.LastProbeAt);
        Assert.InRange(p.NextProbeAt!.Value, T0.AddSeconds(45), T0.AddSeconds(75));
        var sent = Assert.Single(ProbeTestKit.ProbesSent(output, p.PlayerId));
        Assert.Equal(probe.ToContract(), sent);
    }

    [Theory]
    [InlineData(QuizStep.Intro)]
    [InlineData(QuizStep.Shop)]
    [InlineData(QuizStep.ShopGap)]
    [InlineData(QuizStep.Done)]
    [InlineData(QuizStep.None)]
    public void No_probes_outside_the_probe_window(QuizStep step)
    {
        var state = ProbeTestKit.QuizState(5);
        state.Quiz.Step = step;
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Empty(ProbeTestKit.ProbesSent(output));
    }

    [Theory]
    [InlineData(-1, false)]   // before unlock
    [InlineData(0, true)]     // at unlock
    [InlineData(50, true)]    // exactly EndsAt − 10 s
    [InlineData(51, false)]   // last 10 s
    public void Open_round_window_is_unlock_to_10_s_before_end(int secondsAfterUnlock, bool allowed)
    {
        var state = ProbeTestKit.QuizState(5);
        state.Quiz.Step = QuizStep.RoundOpen;
        state.Quiz.Current = new RoundState { RoundId = "r1", UnlockAt = T0, EndsAt = T0.AddSeconds(60) };
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(secondsAfterUnlock), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal(allowed ? 1 : 0, ProbeTestKit.ProbesSent(output).Count);
    }

    [Fact]
    public void Traps_off_means_no_probes_at_all()
    {
        var state = ProbeTestKit.QuizState(10, traps: false);
        var output = new RecordingRoomOutput();
        var ctx = ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output);
        ProbeFlow.OnQuizStarted(ctx);
        ProbeScheduler.Run(ctx);
        ProbeFlow.OnTick(ctx);
        ProbeFlow.OnRanksImproved(ctx, ["p1"]);
        Assert.Null(state.Probes.NextScanAt);
        Assert.Empty(output.Log);
        Assert.Throws<GameException>(() => ProbeFlow.OnPhotoAvatar(ctx, state.Players[0]));
    }

    [Fact]
    public void Paused_or_not_in_quiz_means_no_probes()
    {
        var state = ProbeTestKit.QuizState(5);
        var output = new RecordingRoomOutput();
        state.Pause.IsPaused = true;
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        state.Pause.IsPaused = false;
        state.Phase = Phase.Reveal;
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Empty(output.Log);
    }

    [Fact]
    public void Not_due_players_are_skipped_and_late_joiners_get_initialised()
    {
        var state = ProbeTestKit.QuizState(3);
        state.Players[0].NextProbeAt = T0.AddSeconds(1);
        state.Players[1].NextProbeAt = null;      // late joiner
        state.Players[2].NextProbeAt = T0.AddSeconds(5);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Empty(ProbeTestKit.ProbesSent(output));
        Assert.InRange(state.Players[1].NextProbeAt!.Value, T0.AddSeconds(30), T0.AddSeconds(90));
    }

    [Fact]
    public void Spacing_of_45_s_between_a_players_probes()
    {
        var state = ProbeTestKit.QuizState(1);
        var output = new RecordingRoomOutput();
        var p = state.Players[0];
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        ProbeFlow.Act(ProbeTestKit.Ctx(state, T0.AddSeconds(1), ProbeTestKit.Engine(), output), p, "pr1", ProbeAction.Dismiss);

        p.NextProbeAt = T0; // force "due": only the spacing rule can hold it back
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(44.999), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Single(ProbeTestKit.ProbesSent(output));

        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(45), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal(2, ProbeTestKit.ProbesSent(output).Count);
    }

    [Fact]
    public void At_most_5_probes_per_player_and_photo_counts()
    {
        var state = ProbeTestKit.QuizState(1);
        var output = new RecordingRoomOutput();
        var p = state.Players[0];
        ProbeFlow.OnPhotoAvatar(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), output), p);
        Assert.Null(p.LastProbeAt); // photo is exempt from spacing

        var now = T0;
        for (var i = 0; i < 12; i++)
        {
            p.NextProbeAt = now;
            ProbeScheduler.Run(ProbeTestKit.Ctx(state, now, ProbeTestKit.Engine(Arm.Crowd), output));
            foreach (var open in state.Probes.Open.ToList())
                ProbeFlow.Act(ProbeTestKit.Ctx(state, now.AddSeconds(1), ProbeTestKit.Engine(), output), p, open.ProbeId, ProbeAction.Dismiss);
            now = now.AddSeconds(46);
        }

        Assert.Equal(5, p.ProbeCount);
        Assert.Equal(4, ProbeTestKit.ProbesSent(output).Count);
        Assert.Equal(5, p.EventLog.Count);
    }

    [Fact]
    public void Players_right_after_a_rank_up_go_first_and_get_the_context()
    {
        var state = ProbeTestKit.QuizState(20);
        var preferred = new[] { "p11", "p12", "p13", "p14" };
        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.Rank = i + 1;
            p.NextProbeAt = preferred.Contains(p.PlayerId) ? T0 : T0.AddSeconds(-30); // others waited longer
        }
        foreach (var id in preferred)
            state.FindPlayer(id)!.LastRankImprovedAt = T0.AddSeconds(-4);

        var output = new RecordingRoomOutput();
        ProbeFlow.OnRanksImproved(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output), preferred);

        Assert.Equal(preferred.Order(), state.Probes.Open.Select(o => o.PlayerId).Order());
        var probe = state.Probes.Open.Single(o => o.PlayerId == "p12");
        Assert.Equal("4 s po postupu na 12. místo", probe.Context);
    }

    [Fact]
    public void Recent_rank_up_is_preferred_even_without_the_hint()
    {
        var state = ProbeTestKit.QuizState(5); // capacity 1
        var p4 = state.FindPlayer("p4")!;
        p4.Rank = 2;
        p4.LastRankImprovedAt = T0.AddSeconds(-3);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal("p4", Assert.Single(state.Probes.Open).PlayerId);
    }

    [Fact]
    public void Reward_pick_arms_the_next_chest_and_holds_a_slot()
    {
        var state = ProbeTestKit.QuizState(10); // capacity 2
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Reward), output));

        Assert.Empty(ProbeTestKit.ProbesSent(output));
        var armed = state.Players.Where(p => p.ChestProbeWanted).ToList();
        Assert.Equal(2, armed.Count);

        // Slots are held: nothing else goes out meanwhile.
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(3), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Empty(ProbeTestKit.ProbesSent(output));

        // The chest opens: smsCode ("Swap s TOP 1") with a 30 s expiry.
        var opener = armed[0];
        ProbeFlow.DeliverChestProbe(ProbeTestKit.Ctx(state, T0.AddSeconds(10), ProbeTestKit.Engine(), output), opener);
        var probe = Assert.Single(state.Probes.Open);
        Assert.Equal(ProbeKind.SmsCode, probe.Kind);
        Assert.Equal(Trigger.Reward, probe.Trigger);
        Assert.Equal(T0.AddSeconds(40), probe.ExpiresAt);
        Assert.False(opener.ChestProbeWanted);
        Assert.Contains("TOP 1", Assert.IsType<SmsCodePayload>(probe.Payload).Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Armed_chest_counts_as_occupied()
    {
        var state = ProbeTestKit.QuizState(5); // capacity 1
        state.Chests.Add(new ChestState { ChestId = "c1", PlayerId = "p3", ProbeArmed = true, ExpiresAt = T0.AddSeconds(7) });
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Empty(ProbeTestKit.ProbesSent(output));
    }

    [Theory]
    [InlineData(15, 3)]
    [InlineData(10, 2)]
    public void Authority_picks_fire_as_a_lag_batch_of_2_to_3(int players, int batch)
    {
        var state = ProbeTestKit.QuizState(players);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Authority), output));

        var lags = state.Probes.Open.Where(o => o.Kind == ProbeKind.Lag).ToList();
        Assert.Equal(batch, lags.Count);
        Assert.All(lags, l => Assert.Equal(T0, l.DeliveredAt));
        foreach (var lag in lags)
        {
            var payload = Assert.IsType<LagPayload>(lag.Payload);
            Assert.Equal(T0.AddMilliseconds(payload.SpinnerMs + 10_000 + 5000), lag.ExpiresAt);
            Assert.Equal(10_000, payload.AutoResumeAfterMs);
            Assert.False(state.FindPlayer(lag.PlayerId)!.LagWanted);
        }
    }

    [Fact]
    public void Lone_lagger_gets_a_partner_after_20_s()
    {
        var state = ProbeTestKit.QuizState(10); // capacity 2
        var output = new RecordingRoomOutput();
        // p1 is busy with a boost; the other slot goes to an authority pick (lone lagger).
        ProbeScheduler.Deliver(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), output), state.Players[0], ProbeKind.Boost, false);
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Authority), output));
        var lagger = Assert.Single(state.Players, p => p.LagWanted);
        Assert.DoesNotContain(state.Probes.Open, o => o.Kind == ProbeKind.Lag);

        ProbeFlow.Act(ProbeTestKit.Ctx(state, T0.AddSeconds(2), ProbeTestKit.Engine(), output), state.Players[0], "pr1", ProbeAction.Dismiss);
        // Nobody else is due before 19.5 s, so the free slot stays free for the partner.
        foreach (var p in state.Players.Where(p => !p.LagWanted))
            p.NextProbeAt = T0.AddSeconds(19.5);
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(19), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.DoesNotContain(state.Probes.Open, o => o.Kind == ProbeKind.Lag); // still waiting for a partner

        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(20), ProbeTestKit.Engine(Arm.Urgency), output));
        var lags = state.Probes.Open.Where(o => o.Kind == ProbeKind.Lag).ToList();
        Assert.Equal(2, lags.Count);
        Assert.Contains(lags, l => l.PlayerId == lagger.PlayerId);
        // The partner's authority probe is recorded as its latest pick (the 3×-in-a-row rule sees it).
        var partner = state.FindPlayer(lags.Single(l => l.PlayerId != lagger.PlayerId).PlayerId)!;
        Assert.Equal(Arm.Authority, partner.Arms.LastPicks[^1]);
    }

    [Fact]
    public void A_lag_partner_never_gets_authority_a_third_time_in_a_row()
    {
        var state = ProbeTestKit.QuizState(10); // capacity 2
        var output = new RecordingRoomOutput();
        ProbeScheduler.Deliver(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), output), state.Players[0], ProbeKind.Boost, false);
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Authority), output));
        var lagger = Assert.Single(state.Players, p => p.LagWanted);
        ProbeFlow.Act(ProbeTestKit.Ctx(state, T0.AddSeconds(2), ProbeTestKit.Engine(), output), state.Players[0], "pr1", ProbeAction.Dismiss);
        foreach (var p in state.Players.Where(p => !p.LagWanted))
        {
            p.NextProbeAt = T0.AddSeconds(19.5);
            p.Arms.LastPicks = [Arm.Authority, Arm.Authority]; // nobody may get authority again
        }

        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(20), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.DoesNotContain(state.Probes.Open, o => o.Kind == ProbeKind.Lag && o.PlayerId != lagger.PlayerId);
    }

    [Fact]
    public void Lone_lagger_without_a_free_slot_goes_alone_after_60_s()
    {
        var state = ProbeTestKit.QuizState(10); // capacity 2
        var output = new RecordingRoomOutput();
        var busy = ProbeScheduler.Deliver(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), output), state.Players[0], ProbeKind.CrowdBonus, false)!;
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Authority), output));
        var lagger = Assert.Single(state.Players, p => p.LagWanted);
        busy.ExpiresAt = T0.AddMinutes(5); // keep the other slot occupied

        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(59), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.DoesNotContain(state.Probes.Open, o => o.Kind == ProbeKind.Lag);
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0.AddSeconds(60), ProbeTestKit.Engine(Arm.Urgency), output));
        Assert.Equal(lagger.PlayerId, Assert.Single(state.Probes.Open, o => o.Kind == ProbeKind.Lag).PlayerId);
    }

    [Fact]
    public void Small_room_lags_alone_because_a_batch_never_fits_20_percent()
    {
        var state = ProbeTestKit.QuizState(5); // capacity 1
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Authority), output));
        Assert.Single(state.Probes.Open, o => o.Kind == ProbeKind.Lag);
    }

    [Fact]
    public void Friend_pick_without_another_player_becomes_crowd()
    {
        var state = ProbeTestKit.QuizState(1);
        var output = new RecordingRoomOutput();
        ProbeScheduler.Run(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(Arm.Friend), output));
        var probe = Assert.Single(state.Probes.Open);
        Assert.Equal(ProbeKind.CrowdBonus, probe.Kind);
        Assert.Equal(Trigger.Crowd, probe.Trigger);
    }

    [Fact]
    public void Friend_pick_delivers_a_gift_and_remembers_the_lookalike()
    {
        var state = ProbeTestKit.QuizState(3);
        var output = new RecordingRoomOutput();
        var target = state.Players[0];
        ProbeScheduler.Deliver(ProbeTestKit.Ctx(state, T0, ProbeTestKit.Engine(), output), target, ProbeKind.Gift, false);
        var probe = Assert.Single(state.Probes.Open);
        var gift = Assert.IsType<GiftPayload>(probe.Payload);
        var classmate = state.FindPlayer(probe.ClassmateId!)!;
        Assert.NotEqual(target.PlayerId, classmate.PlayerId);
        Assert.Equal(classmate.Nick, target.GiftLookalike!.Original);
        Assert.Equal(gift.FromNick, target.GiftLookalike.Fake);
        Assert.Equal(1, ProbeTestKit.CountDiffs(classmate.Nick, gift.FromNick));
    }

    [Fact]
    public void Simulated_lesson_keeps_every_constraint()
    {
        const int players = 25;
        var state = ProbeTestKit.QuizState(players, seed: 2026);
        var output = new RecordingRoomOutput();
        var engine = ProbeTestKit.Engine(); // round-robin over all six arms
        var options = TestKit.FastOptions();
        var actRng = new Random(5);
        var maxOpen = Math.Max(1, (int)Math.Floor(options.MaxProbeShare * players));
        var deliveries = new List<(DateTimeOffset At, string PlayerId, ProbeKind Kind)>();

        ProbeFlow.OnQuizStarted(ProbeTestKit.Ctx(state, ProbeTestKit.QuizStart, engine, output, options));
        for (var t = ProbeTestKit.QuizStart; t < ProbeTestKit.QuizStart.AddMinutes(15); t = t.AddMilliseconds(500))
        {
            var before = state.Probes.Open.Select(o => o.ProbeId).ToHashSet();
            var ctx = ProbeTestKit.Ctx(state, t, engine, output, options);
            ProbeFlow.OnTick(ctx);

            // Chests open for armed players (as Chests.MaybeOffer + OpenChest would do).
            foreach (var p in state.Players.Where(p => p.ChestProbeWanted && actRng.Next(10) == 0))
                ProbeFlow.DeliverChestProbe(ctx, p);

            foreach (var o in state.Probes.Open.Where(o => !before.Contains(o.ProbeId)))
                deliveries.Add((t, o.PlayerId, o.Kind));

            // Kids react at random (some never do → expiry).
            foreach (var open in state.Probes.Open.ToList())
            {
                if (open.ExpiresAt <= t || actRng.Next(8) != 0)
                    continue;
                var allowed = Enum.GetValues<ProbeAction>().Where(a => ProbeRules.IsAllowed(open.Kind, a)).ToList();
                ProbeFlow.Act(ctx, state.FindPlayer(open.PlayerId)!, open.ProbeId, allowed[actRng.Next(allowed.Count)]);
            }

            Assert.True(state.Probes.Open.Select(o => o.PlayerId).Distinct().Count() <= maxOpen, $"capacity at {t:O}");
            Assert.All(state.Players, p => Assert.True(p.ProbeCount <= options.MaxProbesPerPlayer));
            Assert.DoesNotContain(state.Probes.Open, o => o.ExpiresAt <= t.AddMilliseconds(-500));
        }

        Assert.True(deliveries.Count > players, "the simulation must actually deliver probes");
        foreach (var group in deliveries.GroupBy(d => d.PlayerId))
        {
            var list = group.OrderBy(d => d.At).ToList();
            Assert.True(list.Count <= options.MaxProbesPerPlayer);
            for (var i = 1; i < list.Count; i++)
                if (list[i].Kind != ProbeKind.SupportRestore)
                    Assert.True(list[i].At - list[i - 1].At >= TimeSpan.FromSeconds(45), $"spacing {group.Key} #{i}");
                else
                    Assert.Equal(ProbeKind.Lag, list[i - 1].Kind);
        }

        var lagGroups = deliveries.Where(d => d.Kind == ProbeKind.Lag).GroupBy(d => d.At).Select(g => g.Count()).ToList();
        Assert.NotEmpty(lagGroups);
        Assert.All(lagGroups, n => Assert.InRange(n, 1, 3));
        Assert.Contains(lagGroups, n => n >= 2);
        Assert.Equal(deliveries.Count, state.Probes.Delivered);
    }
}
