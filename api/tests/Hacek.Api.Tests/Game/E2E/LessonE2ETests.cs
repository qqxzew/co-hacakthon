using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Reports;
using Hacek.Api.Infrastructure.Json;
using static Hacek.Api.Tests.Infrastructure.RecordingRoomOutput;

namespace Hacek.Api.Tests.Game.E2E;

/// <summary>Whole lessons through the real Room (ARCHITECTURE.md §16 "End-to-end"): fake clock, recording output,
/// repo content, managed engine. Each test plays the lesson only through room commands.</summary>
public sealed class LessonE2ETests
{
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

    private static async Task<(LessonHarness H, ClassBot Bot)> LobbyAsync(int students, bool teacher = false, bool traps = true,
        ulong seed = 7, int quizMinutes = 10)
    {
        var h = await LessonHarness.StartAsync(traps, quizMinutes, seed);
        await h.SendAsync(new HostJoinCmd(LessonHarness.HostToken, "host-conn"));
        h.Room.Post(new ResyncConnectionCmd("host-conn", ConnectionRole.Host, null));
        var bot = new ClassBot(h);
        for (var i = 1; i <= students; i++)
            await bot.JoinAsync(i);
        if (teacher)
            await bot.JoinAsync(students + 1, teacher: true);
        return (h, bot);
    }

    /// <summary>Runs the clock (bot reacting every second) until the predicate holds or the limit passes.</summary>
    private static async Task RunUntilAsync(LessonHarness h, ClassBot bot, Func<bool> done, TimeSpan? limit = null)
    {
        var end = h.Clock.UtcNow + (limit ?? TimeSpan.FromMinutes(20));
        while (!done() && h.Clock.UtcNow < end)
        {
            await bot.StepAsync();
            if (done())
                break;
            await h.AdvanceAsync(Step);
        }
        Assert.True(done(), "The lesson did not reach the expected point in time.");
    }

    private static async Task<(LessonHarness H, ClassBot Bot)> PlayToRevealAsync(int students, bool teacher = false, bool traps = true, ulong seed = 7)
    {
        var (h, bot) = await LobbyAsync(students, teacher, traps, seed);
        await h.SendAsync(new StartVideoCmd());
        await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Reveal);
        return (h, bot);
    }

    private static List<T> HostPayloads<T>(LessonHarness h) => [.. h.HostEvents.Select(e => e.Payload).OfType<T>()];

    // ───────────────────────── 1 + 8: full lesson, privacy ─────────────────────────

    [Fact]
    public async Task Full_lesson_with_twelve_students_and_a_teacher_runs_from_lobby_to_closed_room()
    {
        var (h, bot) = await LobbyAsync(12, teacher: true);
        Assert.True(bot.Joins[^1].IsTeacher);
        Assert.All(bot.Joins, j => Assert.True(j.PhotoTile));
        Assert.Equal(13, HostPayloads<PlayerPublic>(h).Count);
        Assert.Equal(13, bot.Joins.Select(j => j.Player.Nick).Distinct().Count());

        await h.SendAsync(new StartVideoCmd());
        Assert.Equal(Phase.Video, h.HostPhase);
        Assert.NotNull(HostPayloads<PhaseChanged>(h)[^1].VideoUrl);

        // The video ends on its own and the quiz starts; every planned round that fits is played.
        await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Quiz, TimeSpan.FromSeconds(h.Options.VideoSeconds + 5));
        await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Reveal);

        var started = HostPayloads<RoundStartedHost>(h);
        var ended = HostPayloads<RoundEndedHost>(h);
        Assert.True(started.Count >= 5, $"only {started.Count} rounds");
        Assert.Equal(Enumerable.Range(1, started.Count), started.Select(r => r.Index));
        Assert.All(started, r => Assert.Equal(started[0].Total, r.Total));
        Assert.Equal(RoundMode.Common, started[0].Mode);
        Assert.Equal(RoundKind.TapFlag, started[0].Kind);
        Assert.Contains(started, r => r.Mode == RoundMode.Personal);
        Assert.Equal(started.Select(r => r.RoundId), ended.Select(r => r.RoundId));
        Assert.Equal(started.Count, started.Select(r => r.RoundId).Distinct().Count());
        Assert.Contains(h.HostEvents, e => e.Name == nameof(IHostClient.ShopOpened));
        Assert.Equal(h.HostEvents.Count(e => e.Name == nameof(IHostClient.ShopOpened)),
            h.HostEvents.Count(e => e.Name == nameof(IHostClient.ShopClosed)));
        Assert.True(bot.Answers > 0);

        // Host order per round: RoundStarted → RoundEnded → Leaderboard (except possibly the last).
        var names = h.HostEvents.Select(e => e.Name).Where(n => n is "RoundStartedHost" or "RoundEndedHost").ToList();
        for (var i = 0; i < names.Count; i++)
            Assert.Equal(i % 2 == 0 ? "RoundStartedHost" : "RoundEndedHost", names[i]);

        // Every player saw every round it took part in, start before end.
        foreach (var pid in bot.PlayerIds)
        {
            var mine = h.Out.PlayerEvents(pid);
            var myStarts = mine.Select(e => e.Payload).OfType<RoundStartedPlayer>().Select(r => r.RoundId).ToList();
            var myEnds = mine.Select(e => e.Payload).OfType<RoundEndedPlayer>().Select(r => r.RoundId).ToList();
            Assert.Equal(myStarts, myEnds);
            Assert.Single(mine.Select(e => e.Payload).OfType<RevealPlayer>());
        }

        // The hidden layer ran (traps on), and the reveal tells it.
        var probes = bot.PlayerIds.SelectMany(pid => h.Out.PlayerEvents(pid)).Select(e => e.Payload).OfType<Probe>().ToList();
        Assert.NotEmpty(probes);
        var reveal = Assert.Single(HostPayloads<RevealHost>(h));
        Assert.True(reveal.MessagesCount > 0);
        Assert.NotNull(reveal.PointsReturned);
        Assert.Equal(3, reveal.Podium.Count);
        Assert.DoesNotContain(reveal.Podium, e => e.Nick == bot.Joins[^1].Player.Nick);

        // Report in reveal: 12 students, numbers shown, token checked.
        Assert.Equal(HubErrorCode.BadToken, await h.RejectAsync(new GetReportCmd("wrong")));
        var report = await h.SendAsync(new GetReportCmd(LessonHarness.HostToken));
        Assert.Equal(12, report.PlayerCount);
        Assert.True(report.NumbersShown);
        Assert.Equal(6, report.Triggers.Count);

        await h.SendAsync(new StartWarmCmd());
        Assert.Equal(Phase.Warm, h.HostPhase);
        // EndLesson: PhaseChanged{ended} to everyone, then the room closes at once (player data gone, keys
        // deleted); only the class-aggregate report is handed to the registry.
        var endedAt = h.Clock.UtcNow;
        await h.SendAsync(new EndLessonCmd());
        Assert.Equal(Phase.Ended, h.HostPhase);
        Assert.Equal(new PhaseChanged(Phase.Ended, null), h.Out.PlayerEvents(bot.PlayerIds[0]).Select(e => e.Payload).OfType<PhaseChanged>().Last());
        await h.Room.DisposeAsync(); // waits for the loop, which closes right after replying
        Assert.Equal([LessonHarness.Code], h.Lifetime.Closed);
        var closure = Assert.Single(h.Lifetime.Closures);
        Assert.Equal(12, closure.Report!.PlayerCount);
        Assert.Equal(endedAt, closure.Report.EndedAt);   // contract v1.3: the frozen report carries the end time
        Assert.True(RoomTokens.Matches(LessonHarness.HostToken, closure.HostTokenHash!));
        Assert.Equal(Target.Close, h.Out.Log[^1].Target);
        Assert.Equal(HubErrorCode.RoomEnded, await h.RejectAsync(new RerollNickCmd(bot.PlayerIds[0])));
        Assert.Equal(HubErrorCode.RoomEnded, await h.RejectAsync(new EndLessonCmd()));
        Assert.Equal(HubErrorCode.RoomEnded, await h.RejectAsync(new GetRoomInfoCmd()));

        // Every payload serializes with the strict contract options.
        foreach (var sent in h.Out.Log.Where(s => s.Payload is not null))
            Assert.False(string.IsNullOrEmpty(JsonSerializer.Serialize(sent.Payload, sent.Payload!.GetType(), HacekJson.Options)));

        // Privacy: no nick, session or connection id in any log line.
        var secrets = bot.Joins.Select(j => j.Player.Nick).Concat(bot.Sessions).Concat(bot.Connections).ToList();
        foreach (var line in h.Logger.Lines)
            Assert.DoesNotContain(secrets, s => line.Contains(s, StringComparison.Ordinal));
    }

    // ───────────────────────── 2: pause ─────────────────────────

    [Fact]
    public async Task Pause_mid_round_shifts_every_deadline_by_the_pause_length()
    {
        var (h, bot) = await LobbyAsync(4);
        await h.SendAsync(new StartQuizCmd());
        var hardReveal = HostPayloads<PhaseChanged>(h)[^1].EndsAt!.Value;
        await RunUntilAsync(h, bot, () => HostPayloads<RoundStartedHost>(h).Count == 1, TimeSpan.FromSeconds(10));
        var round = HostPayloads<RoundStartedHost>(h)[0];
        await h.AdvanceAsync(TimeSpan.FromSeconds(3)); // unlocked, still open

        await h.SendAsync(new PauseCmd());
        await h.SendAsync(new PauseCmd()); // no-op
        Assert.Single(HostPayloads<Paused>(h));
        var answer = ClassBot.AnswerFor(h.Out.PlayerEvents(bot.PlayerIds[0]).Select(e => e.Payload).OfType<RoundStartedPlayer>().Last(), 1);
        Assert.Equal(HubErrorCode.Paused, await h.RejectAsync(new AnswerCmd(bot.PlayerIds[0], round.RoundId, answer)));
        Assert.Equal(HubErrorCode.Paused, await h.RejectAsync(new SkipRoundCmd()));

        // Nothing moves while paused, even past the round's end.
        await h.AdvanceAsync(TimeSpan.FromSeconds(8));
        Assert.Single(HostPayloads<RoundStartedHost>(h));
        Assert.Empty(HostPayloads<RoundEndedHost>(h));

        h.Out.Clear();
        await h.SendAsync(new ResumeCmd());
        var shift = TimeSpan.FromSeconds(8);
        Assert.Equal(new Paused(false), h.HostEvents[0].Payload);
        var phase = Assert.IsType<PhaseChanged>(h.HostEvents[1].Payload);
        Assert.Equal(hardReveal + shift, phase.EndsAt);
        var resent = Assert.IsType<RoundStartedHost>(h.HostEvents[2].Payload);
        Assert.Equal(round.RoundId, resent.RoundId);
        Assert.Equal(round.UnlockAt, resent.UnlockAt); // already past when paused: not shifted
        Assert.Equal(round.EndsAt + shift, resent.EndsAt);

        foreach (var pid in bot.PlayerIds)
        {
            var mine = h.Out.PlayerEvents(pid).Where(e => e.Target == Target.Player).ToList();
            var r = Assert.IsType<RoundStartedPlayer>(mine.First(e => e.Payload is RoundStartedPlayer).Payload);
            Assert.Equal(round.EndsAt + shift, r.EndsAt);
            Assert.IsType<PhaseChanged>(mine[0].Payload);
        }

        // Answers work again and the round ends at the shifted time.
        await h.SendAsync(new AnswerCmd(bot.PlayerIds[0], round.RoundId, answer));
        await h.AdvanceAsync(round.EndsAt + shift - h.Clock.UtcNow - TimeSpan.FromMilliseconds(1));
        Assert.Empty(HostPayloads<RoundEndedHost>(h));
        await h.AdvanceAsync(TimeSpan.FromMilliseconds(1));
        Assert.Single(HostPayloads<RoundEndedHost>(h));
        await h.DisposeAsync();
    }

    // ───────────────────────── 3: snapshot restore ─────────────────────────

    [Fact]
    public async Task Restoring_from_the_snapshot_mid_round_gives_the_same_lesson_as_an_uninterrupted_run()
    {
        async Task<(string Host, Dictionary<string, int> Scores)> Run(bool restore)
        {
            var (h, bot) = await LobbyAsync(10, seed: 99);
            await h.SendAsync(new StartQuizCmd());
            // Same step pattern in both runs; only the restore differs (mid-round 3, after unlock).
            await RunUntilAsync(h, bot, () => HostPayloads<RoundStartedHost>(h).Count == 3);
            var cut = h.Clock.UtcNow.AddSeconds(5);
            await RunUntilAsync(h, bot, () => h.Clock.UtcNow >= cut);
            if (restore)
                await h.RestoreAsync();
            await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Reveal);
            var reveal = HostPayloads<RevealHost>(h).Single();
            var scores = bot.PlayerIds.ToDictionary(pid => pid,
                pid => h.Out.PlayerEvents(pid).Select(e => e.Payload).OfType<RevealPlayer>().Single().FinalScore);
            await h.DisposeAsync();
            return (JsonSerializer.Serialize(reveal, HacekJson.Options), scores);
        }

        var straight = await Run(restore: false);
        var restored = await Run(restore: true);
        Assert.Equal(straight.Scores, restored.Scores);
        Assert.Equal(straight.Host, restored.Host);
    }

    // ───────────────────────── 4: traps off ─────────────────────────

    [Fact]
    public async Task Traps_off_sends_no_probe_and_no_photo_tile()
    {
        var (h, bot) = await LobbyAsync(10, traps: false);
        Assert.All(bot.Joins, j => Assert.False(j.PhotoTile));
        Assert.Equal(HubErrorCode.Invalid, await h.RejectAsync(new SetAvatarCmd(bot.PlayerIds[0], new PhotoChoice())));

        await h.SendAsync(new StartQuizCmd());
        await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Reveal);

        Assert.DoesNotContain(h.Out.Log, s => s.Name is nameof(IPlayerClient.Probe) or nameof(IPlayerClient.AskRequest) or nameof(IPlayerClient.ProbeClosed));
        Assert.Equal(0, HostPayloads<RevealHost>(h).Single().MessagesCount);
        await h.DisposeAsync();
    }

    // ───────────────────────── 5: small class ─────────────────────────

    [Fact]
    public async Task Small_class_hides_every_share_and_the_report_numbers()
    {
        var (h, _) = await PlayToRevealAsync(6);
        var reveal = HostPayloads<RevealHost>(h).Single();
        Assert.Null(reveal.PointsReturned);
        Assert.All(reveal.Counters, c => Assert.Null(c.Share));

        var report = await h.SendAsync(new GetReportCmd(LessonHarness.HostToken));
        Assert.Equal(6, report.PlayerCount);
        Assert.False(report.NumbersShown);
        Assert.All(report.Triggers, t => Assert.Null(t.Share));
        await h.DisposeAsync();
    }

    // ───────────────────────── 6: reconnect, kick ─────────────────────────

    [Fact]
    public async Task Reconnect_mid_round_resumes_the_same_player_with_the_resync_sequence_and_kick_is_final()
    {
        var (h, bot) = await LobbyAsync(4);
        await h.SendAsync(new StartQuizCmd());
        await RunUntilAsync(h, bot, () => HostPayloads<RoundStartedHost>(h).Count == 2);
        await h.AdvanceAsync(TimeSpan.FromSeconds(2));

        var pid = bot.PlayerIds[1];
        var resumed = await h.SendAsync(new JoinCmd(new JoinRequest(LessonHarness.Code, ClassBot.SessionFor(2), null), "conn-2b"));
        Assert.True(resumed.Resumed);
        Assert.Equal(pid, resumed.Player.PlayerId);
        Assert.Equal(Phase.Quiz, resumed.Phase);
        Assert.Equal(bot.Joins[1].Player.Nick, resumed.Player.Nick);

        h.Out.Clear();
        h.Room.Post(new ResyncConnectionCmd("conn-2b", ConnectionRole.Player, pid));
        await h.Room.DrainAsync();
        var names = h.Out.Log.Where(s => s.Target == Target.PlayerConnection && s.Key == "conn-2b").Select(s => s.Name).ToList();
        Assert.Equal(["PhaseChanged", "RoundStartedPlayer", "Leaderboard", "Inventory"], names.Take(4));

        // Host resync mid-round.
        h.Out.Clear();
        await h.SendAsync(new HostJoinCmd(LessonHarness.HostToken, "host-2"));
        h.Room.Post(new ResyncConnectionCmd("host-2", ConnectionRole.Host, null));
        await h.Room.DrainAsync();
        Assert.Equal(["PhaseChanged", "RoundStartedHost", "Leaderboard"],
            h.Out.Log.Where(s => s.Target == Target.HostConnection).Select(s => s.Name));

        // Kick: Kicked → detach → PlayerLeft (+ AnswerCount, a round is open); the session is burnt.
        h.Out.Clear();
        await h.SendAsync(new KickCmd(pid));
        Assert.Equal([Target.Player, Target.DetachPlayer, Target.Host, Target.Host], h.Out.Log.Select(s => s.Target));
        Assert.Equal(nameof(IPlayerClient.Kicked), h.Out.Log[0].Name);
        Assert.Equal(new PlayerLeft(pid), h.Out.Log[2].Payload);
        Assert.Equal(HubErrorCode.Kicked, await h.RejectAsync(new JoinCmd(new JoinRequest(LessonHarness.Code, ClassBot.SessionFor(2), null), "conn-2c")));
        Assert.Equal(HubErrorCode.Invalid, await h.RejectAsync(new RerollNickCmd(pid)));
        Assert.Equal(3, (await h.SendAsync(new GetRoomInfoCmd())).PlayerCount);

        // A new student can still join mid-quiz.
        var late = await h.SendAsync(new JoinCmd(new JoinRequest(LessonHarness.Code, ClassBot.SessionFor(50), null), "conn-50"));
        Assert.False(late.Resumed);
        await h.DisposeAsync();
    }

    // ───────────────────────── 7: reveal now ─────────────────────────

    [Fact]
    public async Task Reveal_now_during_an_open_round_closes_it_then_reveals_and_closes_open_probes()
    {
        var (h, bot) = await LobbyAsync(12);
        bot.ActOnProbes = false;
        await h.SendAsync(new StartQuizCmd());

        HashSet<string> OpenProbes()
        {
            var open = new HashSet<string>();
            foreach (var s in h.Out.Log)
            {
                if (s.Payload is Probe p)
                    open.Add(p.ProbeId);
                else if (s.Payload is ProbeClosed c)
                    open.Remove(c.ProbeId);
            }
            return open;
        }
        bool RoundOpen() => HostPayloads<RoundStartedHost>(h).Count > HostPayloads<RoundEndedHost>(h).Count;

        await RunUntilAsync(h, bot, () => OpenProbes().Count > 0 && RoundOpen());
        var open = OpenProbes();
        var roundId = HostPayloads<RoundStartedHost>(h)[^1].RoundId;

        h.Out.Clear();
        await h.SendAsync(new RevealNowCmd());
        var hostNames = h.HostEvents.Select(e => e.Name).ToList();
        Assert.Equal(["RoundEndedHost", "PhaseChanged", "RevealHost"], hostNames);
        Assert.Equal(roundId, Assert.IsType<RoundEndedHost>(h.HostEvents[0].Payload).RoundId);
        Assert.Equal(new PhaseChanged(Phase.Reveal, null), h.HostEvents[1].Payload);
        Assert.Equal(open, [.. h.Out.Log.Select(s => s.Payload).OfType<ProbeClosed>().Select(c => c.ProbeId)]);
        Assert.Empty(OpenProbes());
        Assert.DoesNotContain(h.Out.Log.Select(s => s.Payload).OfType<RoundEndedPlayer>(), e => e.Chest is not null);

        // Per player: RoundEndedPlayer before PhaseChanged(reveal) before RevealPlayer.
        foreach (var pid in bot.PlayerIds)
        {
            var mine = h.Out.PlayerEvents(pid).Select(e => e.Name).Where(n => n is "RoundEndedPlayer" or "PhaseChanged" or "RevealPlayer").ToList();
            Assert.Equal(["RoundEndedPlayer", "PhaseChanged", "RevealPlayer"], mine);
        }

        Assert.Equal(HubErrorCode.WrongPhase, await h.RejectAsync(new RevealNowCmd()));
        await h.DisposeAsync();
    }

    // ───────────────────────── Lobby rules ─────────────────────────

    [Fact]
    public async Task Lobby_rules_reroll_avatar_worlds_react_and_help()
    {
        var (h, bot) = await LobbyAsync(2);
        var pid = bot.PlayerIds[0];

        var nicks = new HashSet<string> { bot.Joins[0].Player.Nick };
        for (var i = 0; i < 3; i++)
            Assert.True(nicks.Add((await h.SendAsync(new RerollNickCmd(pid))).Nick));
        Assert.Equal(HubErrorCode.NoRerollsLeft, await h.RejectAsync(new RerollNickCmd(pid)));

        Assert.Equal(HubErrorCode.Invalid, await h.RejectAsync(new SetAvatarCmd(pid, new SkinChoice("no-such-skin"))));
        var photo = await h.SendAsync(new SetAvatarCmd(pid, new PhotoChoice()));
        Assert.Equal(AvatarKind.Skin, photo.Avatar.Kind);
        await h.SendAsync(new SetWorldsCmd(pid, [World.Gaming, World.Sms]));

        await h.SendAsync(new HelpRequestCmd(pid));
        h.Room.Post(new ReactCmd(pid, Emoji.Fire));
        h.Room.Post(new ReactCmd(pid, Emoji.Fire)); // inside the cooldown: dropped
        h.Room.Post(new ReactCmd(bot.PlayerIds[1], Emoji.Fire));
        await h.Room.DrainAsync();
        await h.AdvanceAsync(TimeSpan.FromMilliseconds(h.Options.EmojiFlushMs));
        Assert.Equal(new EmojiBurst(Emoji.Fire, 2), Assert.Single(HostPayloads<EmojiBurst>(h)));

        Assert.Equal(HubErrorCode.WrongPhase, await h.RejectAsync(new AnswerCmd(pid, "r1", new TapAnswer("z1"))));
        Assert.Equal(HubErrorCode.WrongPhase, await h.RejectAsync(new PauseCmd()));
        Assert.Equal(HubErrorCode.WrongPhase, await h.RejectAsync(new GetReportCmd(LessonHarness.HostToken)));
        Assert.Equal(HubErrorCode.BadToken, await h.RejectAsync(new HostJoinCmd("nope", "x")));
        Assert.Equal(HubErrorCode.BadToken, await h.RejectAsync(new JoinCmd(new JoinRequest(LessonHarness.Code, ClassBot.SessionFor(77), "nope"), "x")));

        await h.SendAsync(new StartQuizCmd());
        Assert.Equal(HubErrorCode.WrongPhase, await h.RejectAsync(new RerollNickCmd(pid)));
        await RunUntilAsync(h, bot, () => h.HostPhase == Phase.Reveal);
        var report = await h.SendAsync(new GetReportCmd(LessonHarness.HostToken));
        Assert.True(report.HelpRequested);
        await h.DisposeAsync();
    }

    [Fact]
    public async Task Skip_round_closes_the_open_round_and_skips_the_shop()
    {
        var (h, bot) = await LobbyAsync(3);
        await h.SendAsync(new StartQuizCmd());
        await RunUntilAsync(h, bot, () => HostPayloads<RoundStartedHost>(h).Count == 1, TimeSpan.FromSeconds(10));

        await h.SendAsync(new SkipRoundCmd());
        Assert.Single(HostPayloads<RoundEndedHost>(h));
        await h.SendAsync(new SkipRoundCmd()); // results → leaderboard
        Assert.Contains(h.HostEvents, e => e.Name == nameof(IHostClient.Leaderboard));
        await h.SendAsync(new SkipRoundCmd()); // gap → next round (or shop)
        Assert.True(HostPayloads<RoundStartedHost>(h).Count == 2 || h.HostEvents[^1].Name == nameof(IHostClient.ShopOpened));
        await h.DisposeAsync();
    }

    [Fact]
    public async Task End_lesson_closes_the_room_at_once_and_writes_no_more_snapshots()
    {
        var (h, _) = await LobbyAsync(1);
        await h.SendAsync(new EndLessonCmd());
        await h.Room.DisposeAsync();
        Assert.True(h.Closed);
        Assert.Equal(0, h.Timers.Pending);
        Assert.NotNull(Assert.Single(h.Lifetime.Closures).Report);
        // The last stored snapshot is from before EndLesson (the registry deletes it): never an 'ended' one.
        var json = await h.Snapshots.LoadAsync(LessonHarness.Code, CancellationToken.None);
        Assert.NotNull(json);
        Assert.NotEqual(Phase.Ended, RoomStateJson.Deserialize(json).Phase);
    }

    [Fact]
    public async Task A_restored_ended_room_closes_after_the_linger()
    {
        var (h, _) = await LobbyAsync(1);
        // An 'ended' snapshot can only come from an older build; it still goes away by the linger rule.
        var state = RoomStateJson.Deserialize((await h.Snapshots.LoadAsync(LessonHarness.Code, CancellationToken.None))!);
        state.Phase = Phase.Ended;
        state.EndedAt = h.Clock.UtcNow;
        await h.Snapshots.SaveAsync(LessonHarness.Code, RoomStateJson.Serialize(state), state.ExpiresAt, CancellationToken.None);
        await h.RestoreAsync();
        Assert.False(h.Closed);
        await h.Timers.AdvanceAsync(TimeSpan.FromMinutes(h.Options.EndedLingerMinutes), async () =>
        {
            try
            {
                await h.Room.DrainAsync();
            }
            catch (GameException ex) when (ex.Code == HubErrorCode.RoomEnded)
            {
                // closed by this very tick
            }
        });
        await h.Room.DisposeAsync();
        Assert.True(h.Closed);
    }

    [Fact]
    public async Task A_pause_during_results_keeps_the_gap_and_the_chest_window()
    {
        var (h, bot) = await LobbyAsync(4);
        await h.SendAsync(new StartQuizCmd());
        await RunUntilAsync(h, bot, () => HostPayloads<RoundEndedHost>(h).Count == 1);
        var state = await StateAsync(h);
        Assert.Equal(QuizStep.Results, state.Quiz.Step);
        var resultsEnd = state.Quiz.StepEndsAt!.Value;

        // The teacher pauses to discuss the round, for longer than the rest of the Results step.
        await h.SendAsync(new PauseCmd());
        await h.AdvanceAsync(TimeSpan.FromSeconds(10));
        await h.SendAsync(new ResumeCmd());
        var shiftedResultsEnd = resultsEnd.AddSeconds(10);
        Assert.Equal(shiftedResultsEnd, (await StateAsync(h)).Quiz.StepEndsAt);

        await h.AdvanceAsync(shiftedResultsEnd - h.Clock.UtcNow);
        state = await StateAsync(h);
        Assert.Equal(QuizStep.Gap, state.Quiz.Step); // not straight into the next round
        var gapEnd = shiftedResultsEnd.AddMilliseconds(h.Options.GapMs - h.Options.ResultsMs);
        Assert.Equal(gapEnd, state.Quiz.StepEndsAt);
        Assert.All(state.Chests, c => Assert.Equal(gapEnd, c.ExpiresAt)); // still openable until the gap ends
        await h.DisposeAsync();
    }

    private static async Task<RoomState> StateAsync(LessonHarness h)
    {
        await h.Room.DrainAsync();
        return RoomStateJson.Deserialize((await h.Snapshots.LoadAsync(LessonHarness.Code, CancellationToken.None))!);
    }
}
