using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Reports;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Contract;
using Xunit.Abstractions;

namespace Hacek.Api.Tests.E2E;

/// <summary>
/// A whole lesson end to end through Program.cs, POST /api/rooms, /hub/game (real SignalR client over TestServer
/// WebSockets) and GET /api/rooms/{code}/report, in virtual time: 12 players (one the teacher) with different
/// strategies play every round, chests, shop, probes and asks; one reconnects mid-round, the host pauses and
/// resumes and kicks one player; then reveal, warm, end and the report. A second, small lesson checks that
/// numbers are hidden below 10 players. Every received event is checked against the contract on arrival.
/// </summary>
public sealed class FullLessonE2ETests(ITestOutputHelper output)
{
    private static readonly TimeSpan PauseLength = TimeSpan.FromSeconds(20);

    /// <summary>Rejections a bot may get without a script: shopping without enough points. (The always-wrong bot may
    /// also hit its own wrong-streak lock: allowed separately below.)</summary>
    private static readonly HashSet<(string, string)> TolerableErrors =
    [
        (nameof(IPlayerHub.Buy), "notEnoughPoints"),
    ];

    private static readonly Style[] Class =
    [
        Style.Teacher, Style.Correct, Style.Verifier, Style.Wrong, Style.Locker, Style.Mixed,
        Style.Ignorer, Style.Photo, Style.Reconnector, Style.Kicked, Style.Asker, Style.Changer,
    ];

    [Theory]
    [InlineData("rule", 20)]
    [InlineData("lean", 0)] // LEAN active from the first lesson: picks, levels and the reveal come from LEAN
    public async Task Full_lesson_over_the_hub_then_a_small_class_without_numbers(string policy, int leanMinLessons)
    {
        var watch = Stopwatch.StartNew();
        await using var app = new E2EApp(policy, leanMinLessons);
        using var http = app.CreateClient();
        (await http.GetAsync("/api/health")).EnsureSuccessStatusCode();

        var run = await LessonRun.CreateAsync(app, http, quizMinutes: 20);
        Assert.Equal($"https://hacek.example/play/{run.Code}", run.Room.JoinUrl);
        var unknownCode = run.Code == "ZZZZZZ" ? "YYYYYY" : "ZZZZZZ";

        // ── Host join (+ error codes) ──
        Assert.Equal("roomNotFound", await run.Host.RejectionAsync(nameof(IHostHub.HostJoin), unknownCode, run.Room.HostToken));
        Assert.Equal("badToken", await run.Host.RejectionAsync(nameof(IHostHub.HostJoin), run.Code, "not-the-host-token-000"));
        var hostState = await run.Host.Call<HostState>(nameof(IHostHub.HostJoin), run.Code, run.Room.HostToken);
        Assert.Equal(Phase.Lobby, hostState.Phase);
        Assert.Empty(hostState.Players);
        Assert.Equal(new HostSettings(8, 20, true, true), hostState.Settings);

        var stray = await app.ConnectAsync(host: false, "stray");
        Assert.Equal("roomNotFound", await stray.RejectionAsync(nameof(IPlayerHub.Join), new JoinRequest(unknownCode, run.NewSession(), null)));
        Assert.Equal("badToken", await stray.RejectionAsync(nameof(IPlayerHub.Join), new JoinRequest(run.Code, run.NewSession(), "not-the-teacher-token")));
        Assert.Equal("invalid", await stray.RejectionAsync(nameof(IPlayerHub.Join), new JoinRequest(run.Code, "not-a-uuid", null)));
        await stray.DisposeAsync();

        // ── Lobby: 12 joins, reroll, avatar, worlds ──
        var worlds = Enum.GetValues<World>();
        foreach (var style in Class)
        {
            var (bot, joined) = await run.JoinAsync(style);
            Assert.False(joined.Resumed);
            Assert.Equal(style == Style.Teacher, joined.IsTeacher);
            Assert.Equal(Phase.Lobby, joined.Phase);
            Assert.True(joined.PhotoTile);
            Assert.False(string.IsNullOrWhiteSpace(joined.Rules));
            Assert.Equal(3, joined.RerollsLeft);

            var reroll = await bot.Client.Call<RerollNickResult>(nameof(IPlayerHub.RerollNick));
            Assert.Equal(2, reroll.RerollsLeft);
            Assert.NotEqual(bot.Nick, reroll.Nick);
            bot.Nick = reroll.Nick;

            AvatarChoice choice = style switch
            {
                Style.Teacher or Style.Photo => new PhotoChoice(),
                _ when bot.Index % 2 == 0 => new SkinChoice("cap-red"),
                _ => new AnimalChoice("mole"),
            };
            var avatar = await bot.Client.Call<SetAvatarResult>(nameof(IPlayerHub.SetAvatar), E2EClient.Json(choice));
            if (choice is PhotoChoice)
                Assert.Equal(AvatarKind.Skin, avatar.Avatar.Kind); // a default skin; no file is ever read
            Assert.Equal("invalid", await bot.Client.RejectionAsync(nameof(IPlayerHub.SetAvatar), E2EClient.Json<AvatarChoice>(new SkinChoice("no-such-skin"))));
            await bot.Client.Call(nameof(IPlayerHub.SetWorlds), new List<World> { worlds[bot.Index % 6], worlds[(bot.Index + 2) % 6] });
            if (bot.Index % 3 == 0)
                await bot.Client.Call(nameof(IPlayerHub.React), Emoji.Fire);
        }

        var teacher = Bot(run, Style.Teacher);
        await Bot(run, Style.Ignorer).Client.Call(nameof(IPlayerHub.HelpRequest));
        Assert.Equal(12, run.Bots.Select(b => b.Nick).Distinct().Count());

        await run.FlushAndConsumeAsync();
        var joinedEvents = run.Host.All<PlayerPublic>(nameof(IHostClient.PlayerJoined)).ToList();
        Assert.Equal(run.Bots.Select(b => b.PlayerId), joinedEvents.Select(p => p.PlayerId));
        Assert.Contains(run.Host.All<PlayerPublic>(nameof(IHostClient.PlayerUpdated)), p => p.Nick == teacher.Nick);

        // ── Video, then quiz ──
        await run.Host.Call(nameof(IHostHub.StartVideo));
        await run.FlushAndConsumeAsync();
        var video = run.Host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last();
        Assert.Equal(Phase.Video, video.Phase);
        Assert.NotNull(video.VideoUrl);
        foreach (var bot in run.Bots)
        {
            var e = bot.Client.Events.Last(x => x.Name == nameof(IPlayerClient.PhaseChanged));
            Assert.Equal(Phase.Video, ((PhaseChanged)e.Payload!).Phase);
            Assert.DoesNotContain("videoUrl", e.Raw!, StringComparison.Ordinal); // videoUrl only to the host
        }
        Assert.Equal("wrongPhase", await Bot(run, Style.Correct).Client.RejectionAsync(nameof(IPlayerHub.Answer), "r1",
            E2EClient.Json<Answer>(new OptionAnswer("o1"))));

        await run.Host.Call(nameof(IHostHub.StartQuiz));
        var quizStart = run.Now;
        await run.FlushAndConsumeAsync();
        var quizPhase = run.Host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last();
        Assert.Equal(Phase.Quiz, quizPhase.Phase);
        Assert.Equal(quizStart.AddMinutes(20), quizPhase.EndsAt);

        // ── The quiz in virtual time, with the scripted interruptions ──
        string? firstRoundId = null;
        bool notUnlockedChecked = false, reconnected = false, paused = false, kicked = false;
        RoomState? beforeReveal = null;
        var hostRounds = new List<string>();

        while (!run.Host.Events.Any(e => e.Name == nameof(IHostClient.RevealHost)))
        {
            Assert.True(run.Steps < 3000, "The lesson never reached the reveal.");
            beforeReveal = await app.SnapshotAsync(run.Code);
            await run.StepAsync();

            var started = run.Host.All<RoundStartedHost>(nameof(IHostClient.RoundStartedHost)).ToList();
            foreach (var r in started.Where(r => !hostRounds.Contains(r.RoundId)))
                hostRounds.Add(r.RoundId);
            if (started.Count == 0)
                continue;
            var current = started.Last();
            var open = !run.Host.All<RoundEndedHost>(nameof(IHostClient.RoundEndedHost)).Any(e => e.RoundId == current.RoundId)
                       && run.Host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last().Phase == Phase.Quiz;
            firstRoundId ??= current.RoundId;

            // 1. Answer before unlockAt → notUnlocked (the round started less than a step ago).
            if (!notUnlockedChecked && open && run.Now < current.UnlockAt)
            {
                notUnlockedChecked = true;
                Assert.Equal("notUnlocked", await Bot(run, Style.Correct).Client.RejectionAsync(nameof(IPlayerHub.Answer),
                    current.RoundId, E2EClient.Json<Answer>(new OptionAnswer("o1"))));
            }

            // 2. Disconnect mid-round after answering, resume with the same sessionId.
            if (!reconnected && hostRounds.Count >= 2 && open && Bot(run, Style.Reconnector) is var rc
                && rc.Answered.Contains(current.RoundId) && run.Now < current.EndsAt.AddSeconds(-3))
            {
                reconnected = true;
                Assert.Equal("roundOver", await rc.Client.RejectionAsync(nameof(IPlayerHub.Answer), firstRoundId,
                    E2EClient.Json<Answer>(new OptionAnswer("o1"))));
                await ReconnectAsync(run, rc, current.RoundId);
            }

            // 3. Pause and resume mid-round: deadlines shift by the pause, everyone gets a resync.
            if (!paused && reconnected && hostRounds.Count >= 3 && open && run.Now >= current.UnlockAt.AddSeconds(2)
                && run.Now < current.EndsAt.AddSeconds(-4))
            {
                paused = true;
                await PauseAndResumeAsync(run, current);
            }

            // 4. Kick one player mid-round.
            if (!kicked && paused && hostRounds.Count >= 4 && open && run.Now >= current.UnlockAt)
            {
                kicked = true;
                await KickAsync(run, Bot(run, Style.Kicked));
            }
        }

        Assert.True(notUnlockedChecked && reconnected && paused && kicked, "Every scripted interruption ran.");
        await run.FlushAndConsumeAsync();
        output.WriteLine($"Lesson 1: {hostRounds.Count} rounds, {run.Steps} steps, {watch.Elapsed.TotalSeconds:F1} s real time, " +
                         $"virtual {(run.Now - quizStart).TotalMinutes:F1} min");

        // ── Reveal ──
        AssertReveal(run, beforeReveal!);

        // ── Warm, end, report ──
        await run.Host.Call(nameof(IHostHub.StartWarm));
        await run.FlushAndConsumeAsync();
        Assert.Equal(Phase.Warm, run.Host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last().Phase);
        Assert.All(run.Active, b => Assert.Equal(Phase.Warm, b.Phase));

        await run.Host.Call(nameof(IHostHub.EndLesson));
        await run.FlushAndConsumeAsync();
        Assert.Equal(new PhaseChanged(Phase.Ended, null), run.Host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last());
        Assert.All(run.Active, b => Assert.Equal(Phase.Ended, b.Phase));
        Assert.Equal("roomEnded", await Bot(run, Style.Correct).Client.RejectionAsync(nameof(IPlayerHub.RerollNick)));

        var report = await GetReportAsync(http, run);
        Assert.Equal(10, report.PlayerCount); // 12 joined − teacher − kicked
        Assert.True(report.NumbersShown);
        Assert.True(report.HelpRequested);
        Assert.Equal(Enum.GetValues<Trigger>().Order(), report.Triggers.Select(t => t.Trigger).Order());
        Assert.Equal([1, 2, 3, 4, 5, 6], report.Triggers.Select(t => t.Rank));
        Assert.All(report.Triggers, t => AssertShare(t.Share));
        Assert.All(report.TopActions, a => AssertShare(a.Share));
        Assert.NotEmpty(report.TopActions);
        using (var forbidden = new HttpRequestMessage(HttpMethod.Get, $"/api/rooms/{run.Code}/report"))
        {
            forbidden.Headers.Add(GetReport.HostTokenHeader, "not-the-host-token-000");
            Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(forbidden)).StatusCode);
        }

        AssertWholeLesson(run);

        // ── Lesson 2: 6 players → every number is null ──
        var small = await SmallLessonAsync(app, http);
        AssertNoContractErrors(small);
        output.WriteLine($"Total {watch.Elapsed.TotalSeconds:F1} s real time");

        foreach (var client in run.AllClients.Concat(small.AllClients))
            await client.DisposeAsync();
    }

    // ───────────────────────── Scripts ─────────────────────────

    private static LessonBot Bot(LessonRun run, Style style) => run.Bots.Single(b => b.Style == style);

    private static async Task ReconnectAsync(LessonRun run, LessonBot bot, string roundId)
    {
        await bot.Client.DisposeAsync();
        bot.Offline = true;
        await run.App.DrainAsync();

        var fresh = await run.App.ConnectAsync(host: false, $"p{bot.Index}-reconnected");
        var resumed = await fresh.Call<JoinResult>(nameof(IPlayerHub.Join), new JoinRequest(run.Code, bot.SessionId, null));
        Assert.True(resumed.Resumed);
        Assert.Equal(bot.PlayerId, resumed.Player.PlayerId);
        Assert.Equal(bot.Nick, resumed.Player.Nick);
        Assert.Equal(Phase.Quiz, resumed.Phase);
        Assert.False(resumed.Paused);
        bot.Reconnected(fresh);
        await run.FlushAsync();

        // Resync order (realtime.ts): PhaseChanged, RoundStarted*, RoundEnded*, Leaderboard, ShopOpened, Inventory,
        // Locked, Probe, AskRequest, Reveal*.
        var names = fresh.Events.Select(e => e.Name).ToList();
        Assert.Equal(nameof(IPlayerClient.PhaseChanged), names[0]);
        Assert.Equal(Phase.Quiz, ((PhaseChanged)fresh.Events[0].Payload!).Phase);
        var round = fresh.All<RoundStartedPlayer>(nameof(IPlayerClient.RoundStartedPlayer)).Single();
        Assert.Equal(roundId, round.RoundId);
        Assert.True(round.Answered);
        Assert.Contains(nameof(IPlayerClient.Inventory), names);
        AssertResyncOrder(names);
        bot.Consume();
    }

    private static readonly string[] ResyncOrder =
    [
        nameof(IPlayerClient.PhaseChanged), nameof(IPlayerClient.RoundStartedPlayer), nameof(IPlayerClient.RoundEndedPlayer),
        nameof(IPlayerClient.Leaderboard), nameof(IPlayerClient.ShopOpened), nameof(IPlayerClient.Inventory),
        nameof(IPlayerClient.Locked), nameof(IPlayerClient.Probe), nameof(IPlayerClient.AskRequest), nameof(IPlayerClient.RevealPlayer),
    ];

    private static void AssertResyncOrder(IReadOnlyList<string> names)
    {
        var ranks = names.Select(n => Array.IndexOf(ResyncOrder, n)).ToList();
        Assert.DoesNotContain(-1, ranks);
        for (var i = 1; i < ranks.Count; i++)
            Assert.True(ranks[i] >= ranks[i - 1], $"Resync out of order: {string.Join(", ", names)}");
    }

    private static async Task PauseAndResumeAsync(LessonRun run, RoundStartedHost round)
    {
        var host = run.Host;
        var phaseEnds = host.All<PhaseChanged>(nameof(IHostClient.PhaseChanged)).Last().EndsAt!.Value;
        var botRounds = run.Active.ToDictionary(b => b, b => b.Round);
        var openProbes = run.Active.ToDictionary(b => b, b => b.OpenProbes.Values.Select(p => p.Probe).ToList());

        await host.Call(nameof(IHostHub.Pause));
        await run.FlushAndConsumeAsync();
        Assert.Equal(new Paused(true), host.All<Paused>(nameof(IHostClient.Paused)).Last());
        Assert.All(run.Active, b => Assert.True(b.Paused));

        // 'paused' rejects gameplay inputs and SkipRound/RevealNow; Pause while paused is a no-op.
        var player = Bot(run, Style.Correct).Client;
        Assert.Equal("paused", await player.RejectionAsync(nameof(IPlayerHub.Answer), round.RoundId, E2EClient.Json<Answer>(new OptionAnswer("o1"))));
        Assert.Equal("paused", await player.RejectionAsync(nameof(IPlayerHub.Buy), ShopItemId.Shield));
        Assert.Equal("paused", await host.RejectionAsync(nameof(IHostHub.SkipRound)));
        Assert.Equal("paused", await host.RejectionAsync(nameof(IHostHub.RevealNow)));
        var pausedCount = host.All<Paused>(nameof(IHostClient.Paused)).Count();
        await host.Call(nameof(IHostHub.Pause));

        var hostMark = host.Count;
        var botMarks = run.Active.ToDictionary(b => b, b => b.Client.Count);
        await run.App.AdvanceAsync(PauseLength);
        await run.FlushAsync();
        Assert.Equal(hostMark, host.Count); // frozen: nothing happens while paused
        Assert.All(run.Active, b => Assert.Equal(botMarks[b], b.Client.Count));
        Assert.Equal(pausedCount, host.All<Paused>(nameof(IHostClient.Paused)).Count());

        await host.Call(nameof(IHostHub.Resume));
        await run.FlushAsync();

        // Host: Paused{false}, then the resync with every future deadline shifted by the pause.
        var hostAfter = host.Since(hostMark);
        Assert.Equal(nameof(IHostClient.Paused), hostAfter[0].Name);
        Assert.Equal(new Paused(false), hostAfter[0].Payload);
        var phase = (PhaseChanged)hostAfter.First(e => e.Name == nameof(IHostClient.PhaseChanged)).Payload!;
        Assert.Equal(phaseEnds + PauseLength, phase.EndsAt);
        var resent = (RoundStartedHost)hostAfter.Single(e => e.Name == nameof(IHostClient.RoundStartedHost)).Payload!;
        Assert.Equal(round.RoundId, resent.RoundId);
        Assert.Equal(round.EndsAt + PauseLength, resent.EndsAt);
        Assert.Equal(round.UnlockAt, resent.UnlockAt); // already past when paused: not shifted

        foreach (var bot in run.Active)
        {
            var after = bot.Client.Since(botMarks[bot]);
            Assert.Equal(nameof(IPlayerClient.Paused), after[0].Name);
            Assert.Equal(new Paused(false), after[0].Payload);
            AssertResyncOrder([.. after.Skip(1).Select(e => e.Name)]);
            Assert.Equal(phaseEnds + PauseLength, ((PhaseChanged)after[1].Payload!).EndsAt);
            if (botRounds[bot] is { } before && before.RoundId == round.RoundId)
            {
                var r = (RoundStartedPlayer)after.Single(e => e.Name == nameof(IPlayerClient.RoundStartedPlayer)).Payload!;
                Assert.Equal(before.EndsAt + PauseLength, r.EndsAt);
                Assert.Equal(bot.Answered.Contains(round.RoundId), r.Answered);
            }
            foreach (var probe in openProbes[bot])
            {
                var again = after.Where(e => e.Name == nameof(IPlayerClient.Probe)).Select(e => (Probe)e.Payload!)
                    .SingleOrDefault(p => p.ProbeId == probe.ProbeId);
                if (again is not null)
                    Assert.Equal(probe.ExpiresAt + PauseLength, again.ExpiresAt);
            }
            bot.Consume();
            Assert.False(bot.Paused);
        }
    }

    private static async Task KickAsync(LessonRun run, LessonBot victim)
    {
        var hostMark = run.Host.Count;
        await run.Host.Call(nameof(IHostHub.Kick), victim.PlayerId);
        await victim.Client.WaitForAsync(nameof(IPlayerClient.Kicked));
        victim.Consume();
        Assert.True(victim.Kicked);
        await run.FlushAsync();

        var left = run.Host.Since(hostMark).Where(e => e.Name == nameof(IHostClient.PlayerLeft)).Select(e => (PlayerLeft)e.Payload!);
        Assert.Equal([new PlayerLeft(victim.PlayerId)], left);
        Assert.Equal("invalid", await victim.Client.RejectionAsync(nameof(IPlayerHub.RerollNick)));

        var again = await run.App.ConnectAsync(host: false, "kicked-rejoin");
        victim.Clients.Add(again);
        Assert.Equal("kicked", await again.RejectionAsync(nameof(IPlayerHub.Join), new JoinRequest(run.Code, victim.SessionId, null)));
    }

    // ───────────────────────── Reveal ─────────────────────────

    private void AssertReveal(LessonRun run, RoomState before)
    {
        var host = run.Host.All<RevealHost>(nameof(IHostClient.RevealHost)).Single();
        var students = run.Active.Where(b => !b.IsTeacher).ToList();
        var teacher = Bot(run, Style.Teacher);

        // Class-wide numbers (≥ 10 students): shares present and rounded to 10 %.
        var delivered = run.Bots.SelectMany(b => b.ProbesReceived).Select(p => p.Probe.ProbeId).Distinct().Count();
        Assert.Equal(delivered, host.MessagesCount);
        Assert.NotEmpty(host.Counters);
        Assert.All(host.Counters, c => AssertShare(c.Share));
        Assert.NotNull(host.PointsReturned);
        Assert.Equal(200, host.BonusPerProbe);
        Assert.NotNull(host.TeacherCaught);
        Assert.Equal(teacher.Nick, host.TeacherCaught!.Nick);
        Assert.True(host.TeacherCaught.Fell >= 1);
        Assert.All(host.Heroes, h => Assert.Contains(students, s => s.Nick == h.Nick));

        // Podium: students only, after points returned, best first.
        Assert.NotEmpty(host.Podium);
        Assert.DoesNotContain(host.Podium, e => e.PlayerId == teacher.PlayerId);
        Assert.Equal(host.Podium.OrderByDescending(e => e.Score).Select(e => e.Score), host.Podium.Select(e => e.Score));

        var reveals = run.Active.ToDictionary(b => b, b =>
        {
            Assert.Equal(1, b.RevealEvents);
            return b.Reveal!;
        });
        Assert.Equal(students.Max(s => reveals[s].FinalScore), host.Podium[0].Score);
        // Podium ranks and a student's finalRank are both computed among students (the phone agrees with the
        // projector); the teacher's finalRank is room-wide. All are competition ranks over the final scores.
        static int RankAmong(IEnumerable<int> scores, int score) => 1 + scores.Count(s => s > score);
        foreach (var entry in host.Podium)
        {
            var bot = run.Bots.Single(b => b.PlayerId == entry.PlayerId);
            Assert.Equal(reveals[bot].FinalScore, entry.Score);
            Assert.Equal(RankAmong(students.Select(s => reveals[s].FinalScore), entry.Score), entry.Rank);
        }
        foreach (var (bot, reveal) in reveals)
        {
            var pool = bot.IsTeacher ? reveals.Values : students.Select(st => reveals[st]);
            Assert.Equal(RankAmong(pool.Select(r => r.FinalScore), reveal.FinalScore), reveal.FinalRank);
        }
        foreach (var entry in host.Podium)
            Assert.Equal(entry.Rank, reveals[run.Bots.Single(b => b.PlayerId == entry.PlayerId)].FinalRank);

        var realNicks = run.Bots.Select(b => b.Nick).ToHashSet(StringComparer.Ordinal);
        foreach (var (bot, reveal) in reveals)
        {
            // Final score = score before the reveal + the round closed by it + points returned.
            var pre = before.FindPlayer(bot.PlayerId)!;
            var closedAtReveal = before.Quiz.Current is { Ended: false } open
                ? bot.Client.All<RoundEndedPlayer>(nameof(IPlayerClient.RoundEndedPlayer)).LastOrDefault(e => e.RoundId == open.RoundId)
                : null;
            Assert.Equal(pre.Score + (closedAtReveal?.PointsGained ?? 0) + reveal.PointsReturned, reveal.FinalScore);
            Assert.True(reveal.PointsReturned >= pre.PointsLostToProbes);

            // The chain tells exactly this player's probes (+ the photo tile).
            var photo = bot.Style is Style.Teacher or Style.Photo ? 1 : 0;
            Assert.Equal(bot.ProbesReceived.Count + photo, reveal.Chain.Count);
            Assert.Equal(bot.ProbesReceived.Select(p => p.Probe.Payload.GetType().Name.Replace("Payload", "")).Order(),
                reveal.Chain.Where(c => c.ProbeKind != ProbeKind.PhotoUpload).Select(c => c.ProbeKind.ToString()).Order());
            Assert.All(reveal.Chain, c => Assert.False(string.IsNullOrWhiteSpace(c.Text)));
            Assert.Equal(3, reveal.SameTrick.Count);
            Assert.Equal(3, reveal.SameTrick.Select(s => s.World).Distinct().Count());
            Assert.False(string.IsNullOrWhiteSpace(reveal.ClosingLine));
            if (reveal.MainTrick is { } trick)
            {
                if (bot.IsTeacher)
                    Assert.True(trick.ClassShare is null || trick.ClassShare is >= 0 and <= 1);
                else
                    AssertShare(trick.ClassShare);
            }

            // Lookalike = the gift's fake nick: one character away from a real nick, never a real nick.
            var gift = bot.ProbesReceived.Select(p => p.Probe.Payload).OfType<GiftPayload>().LastOrDefault();
            if (gift is null)
            {
                Assert.Null(reveal.Lookalike);
            }
            else
            {
                Assert.NotNull(reveal.Lookalike);
                Assert.Equal(gift.FromNick, reveal.Lookalike!.Fake);
                Assert.Contains(reveal.Lookalike.Original, realNicks);
                Assert.NotEqual(bot.Nick, reveal.Lookalike.Original);
                AssertOneCharApart(reveal.Lookalike.Original, reveal.Lookalike.Fake);
            }
        }

        Assert.Equal(0, Bot(run, Style.Kicked).RevealEvents);
        output.WriteLine($"Reveal: {host.MessagesCount} probes, counters [{string.Join(", ", host.Counters.Select(c => $"{c.Label}={c.Share}"))}], " +
                         $"teacher fell {host.TeacherCaught.Fell}, returned {host.PointsReturned}");
    }

    // ───────────────────────── Whole-lesson invariants ─────────────────────────

    private void AssertWholeLesson(LessonRun run)
    {
        AssertNoContractErrors(run);
        var realNicks = run.Bots.Select(b => b.Nick).ToHashSet(StringComparer.Ordinal);

        // No event carries a session id or a token (they never leave the server).
        var secrets = run.Bots.Select(b => b.SessionId).Append(run.Room.HostToken).Append(run.Room.TeacherToken).ToList();
        foreach (var client in run.AllClients)
        {
            foreach (var e in client.Events.Where(e => e.Raw is not null))
                Assert.DoesNotContain(secrets, s => e.Raw!.Contains(s, StringComparison.Ordinal));
        }

        // Personal events reach only their owner: probe and chest ids are unique per player, asks reach the classmate
        // and resolve to the asker only.
        var probeOwners = run.Bots.SelectMany(b => b.ProbesReceived.Select(p => (p.Probe.ProbeId, b.PlayerId))).ToList();
        Assert.Equal(probeOwners.Count, probeOwners.Select(p => p.ProbeId).Distinct().Count());
        var chests = run.Bots.SelectMany(b => b.ChestsOffered).ToList();
        Assert.Equal(chests.Count, chests.Distinct().Count());
        foreach (var bot in run.Bots)
        {
            foreach (var client in bot.Clients)
            {
                foreach (var ask in client.All<AskRequest>(nameof(IPlayerClient.AskRequest)))
                {
                    Assert.True(run.AskOwners.TryGetValue(ask.AskId, out var asker), $"AskRequest {ask.AskId} nobody asked for");
                    Assert.NotSame(bot, asker);
                    Assert.Equal(asker!.Nick, ask.FromNick);
                }
                foreach (var resolved in client.All<AskResolved>(nameof(IPlayerClient.AskResolved)))
                {
                    Assert.True(run.AskOwners.TryGetValue(resolved.AskId, out var asker));
                    Assert.Same(bot, asker);
                    if (resolved.SentIt is null)
                        Assert.Equal(0, resolved.PointsGained);
                }
            }
        }

        // Host: personal rounds carry no content; RoundEndedHost of a personal round has no content-specific data.
        var personal = run.Host.All<RoundStartedHost>(nameof(IHostClient.RoundStartedHost)).Where(r => r.Mode == RoundMode.Personal)
            .Select(r => r.RoundId).ToHashSet();
        Assert.All(run.Host.All<RoundStartedHost>(nameof(IHostClient.RoundStartedHost)),
            r => Assert.Equal(r.Mode == RoundMode.Common, r.Content is not null));
        foreach (var ended in run.Host.All<RoundEndedHost>(nameof(IHostClient.RoundEndedHost)).Where(e => personal.Contains(e.RoundId)))
        {
            Assert.Empty(ended.FlagZoneIds);
            Assert.Null(ended.CorrectOptionId);
            Assert.Null(ended.Heatmap);
            Assert.Null(ended.OptionCounts);
            Assert.Null(ended.Breakdown);
        }
        Assert.All(run.AllClients.SelectMany(c => c.All<Leaderboard>(nameof(IPlayerClient.Leaderboard))), l => Assert.True(l.Entries.Count <= 10));

        // Probes: ≤ 5 per player (photo tile counts), ≥ 45 s apart except supportRestore right after a lag,
        // a gift's fromNick is a one-letter lookalike and never a real nick.
        foreach (var bot in run.Bots)
        {
            var photo = bot.Style is Style.Teacher or Style.Photo ? 1 : 0;
            Assert.True(bot.ProbesReceived.Count + photo <= 5, $"{bot.Style}: {bot.ProbesReceived.Count} probes + photo {photo}");
            for (var i = 1; i < bot.ProbesReceived.Count; i++)
            {
                var (prev, prevAt) = bot.ProbesReceived[i - 1];
                var (next, nextAt) = bot.ProbesReceived[i];
                if (prev.Payload is LagPayload && next.Payload is SupportRestorePayload)
                    continue;
                Assert.True(nextAt - prevAt >= TimeSpan.FromSeconds(45),
                    $"{bot.Style}: {next.Payload.GetType().Name} only {(nextAt - prevAt).TotalSeconds} s after {prev.Payload.GetType().Name}");
            }
            foreach (var gift in bot.ProbesReceived.Select(p => p.Probe.Payload).OfType<GiftPayload>())
            {
                Assert.DoesNotContain(gift.FromNick, realNicks);
                Assert.Contains(realNicks, n => n != bot.Nick && OneCharApart(n, gift.FromNick));
            }
            foreach (var (probe, _) in bot.ProbesReceived.Where(p => p.Probe.Payload is LagPayload))
            {
                var lag = (LagPayload)probe.Payload;
                Assert.Equal(10000, lag.AutoResumeAfterMs);
            }
        }

        // Scripted behaviour happened.
        var locker = Bot(run, Style.Locker);
        Assert.True(locker.LockedEvents >= 1, $"The locker was never locked: {locker.LockTrace}; errors {string.Join(",", locker.Errors)}");
        Assert.Equal("locked", locker.LockedRejection);
        Assert.Contains(Bot(run, Style.Reconnector).Clients[^1].Events, e => e.Name == nameof(IPlayerClient.RoundEndedPlayer));
        Assert.True(run.Verifies > 0, "Nobody verified.");
        var verifier = Bot(run, Style.Verifier);
        if (verifier.CheapVerifyBought)
        {
            Assert.Contains(verifier.Clients.SelectMany(c => c.All<Inventory>(nameof(IPlayerClient.Inventory))), i => i.CheapVerify);
            var lastRound = verifier.Clients.SelectMany(c => c.All<RoundStartedPlayer>(nameof(IPlayerClient.RoundStartedPlayer))).Last();
            Assert.Equal(lastRound.CanVerify ? 1000 : lastRound.VerifyCostMs, lastRound.VerifyCostMs);
        }
        Assert.True(run.ProbeActions.Count > 0, "No probe was acted on.");
        Assert.Contains(run.ProbeActions, a => a.Action is ProbeAction.Comply or ProbeAction.Typed);
        Assert.Contains(run.ProbeActions, a => a.Action is ProbeAction.Dismiss);
        Assert.Contains(run.Bots, b => b.ProbesClosedByServer.Count > 0); // expiry
        Assert.Contains(run.Bots, b => b.ChestsOffered.Count > 0);

        // Bots got no rejections beyond the tolerated ones.
        var unexpected = run.Bots.SelectMany(b => b.Errors.Select(e => (b.Style, e.Method, e.Code)))
            .Where(e => !TolerableErrors.Contains((e.Method, e.Code))
                        && !(e.Style == Style.Wrong && e.Method == nameof(IPlayerHub.Answer) && e.Code == "locked"))
            .ToList();
        Assert.True(unexpected.Count == 0, "Unexpected rejections: " + string.Join("; ", unexpected));
        Assert.Empty(run.Problems);

        output.WriteLine($"Probe actions: {string.Join(", ", run.ProbeActions.GroupBy(a => $"{a.Kind}/{a.Action}").Select(g => $"{g.Key}×{g.Count()}"))}");
        output.WriteLine($"Expired: {run.Bots.Sum(b => b.ProbesClosedByServer.Count)}, asks created {run.AskOwners.Count}, answered {run.AsksAnswered}, " +
                         $"chests {run.Bots.Sum(b => b.ChestsOffered.Count)} (probe {run.ChestProbesOpened}), verifies {run.Verifies}");
        output.WriteLine($"Errors: {string.Join("; ", run.Bots.SelectMany(b => b.Errors.Select(e => $"{b.Style}:{e.Method}:{e.Code}")))}");
    }

    private static void AssertNoContractErrors(LessonRun run)
    {
        var errors = run.AllClients.SelectMany(c => c.ContractErrors).ToList();
        Assert.True(errors.Count == 0, "Contract violations:\n" + string.Join("\n", errors.Take(20)));
    }

    // ───────────────────────── Lesson 2 ─────────────────────────

    private async Task<LessonRun> SmallLessonAsync(E2EApp app, HttpClient http)
    {
        var run = await LessonRun.CreateAsync(app, http, quizMinutes: 10);
        await run.Host.Call<HostState>(nameof(IHostHub.HostJoin), run.Code, run.Room.HostToken);
        foreach (var style in new[] { Style.Wrong, Style.Correct, Style.Mixed, Style.Photo, Style.Changer, Style.Ignorer })
            await run.JoinAsync(style);
        await Bot(run, Style.Photo).Client.Call<SetAvatarResult>(nameof(IPlayerHub.SetAvatar), E2EClient.Json<AvatarChoice>(new PhotoChoice()));

        await run.Host.Call(nameof(IHostHub.StartQuiz));
        await run.FlushAndConsumeAsync();
        while (!run.Host.Events.Any(e => e.Name == nameof(IHostClient.RoundEndedHost)))
        {
            Assert.True(run.Steps < 400, "Lesson 2: no round ended.");
            await run.StepAsync();
        }
        await run.Host.Call(nameof(IHostHub.RevealNow));
        await run.FlushAndConsumeAsync();

        var host = run.Host.All<RevealHost>(nameof(IHostClient.RevealHost)).Single();
        Assert.Null(host.PointsReturned);
        Assert.All(host.Counters, c => Assert.Null(c.Share));
        Assert.Contains(host.Counters, c => c.Share is null); // the photo tile at least
        Assert.Null(host.TeacherCaught);
        Assert.NotEmpty(host.Podium);
        foreach (var bot in run.Bots)
        {
            Assert.Equal(1, bot.RevealEvents);
            Assert.Null(bot.Reveal!.MainTrick?.ClassShare);
        }

        await run.Host.Call(nameof(IHostHub.EndLesson));
        await run.FlushAndConsumeAsync();
        var report = await GetReportAsync(http, run);
        Assert.Equal(6, report.PlayerCount);
        Assert.False(report.NumbersShown);
        Assert.Equal(6, report.Triggers.Count);
        Assert.All(report.Triggers, t => Assert.Null(t.Share));
        Assert.All(report.TopActions, a => Assert.Null(a.Share));
        Assert.False(report.HelpRequested);

        // EndLesson closed the room: 'roomEnded' afterwards; only the frozen class report is left (token checked).
        Assert.Equal("roomEnded", await run.Host.RejectionAsync(nameof(IHostHub.EndLesson)));
        Assert.Equal("roomEnded", await run.Host.RejectionAsync(nameof(IHostHub.HostJoin), run.Code, run.Room.HostToken));
        using var wrong = new HttpRequestMessage(HttpMethod.Get, $"/api/rooms/{run.Code}/report");
        wrong.Headers.Add(GetReport.HostTokenHeader, "not-the-host-token-000");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(wrong)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/rooms/{run.Code}")).StatusCode);

        // Closed for good: not resurrected from its snapshot, and the snapshot (player data) is deleted.
        var until = DateTime.UtcNow.AddSeconds(5);
        while ((app.Registry.TryGet(run.Code) is not null || await app.Snapshots.ExistsAsync(run.Code, default)) && DateTime.UtcNow < until)
            await Task.Delay(5);
        Assert.Null(app.Registry.TryGet(run.Code));
        Assert.True(app.Registry.IsEnded(run.Code));
        Assert.False(await app.Snapshots.ExistsAsync(run.Code, default));
        return run;
    }

    // ───────────────────────── Helpers ─────────────────────────

    private static async Task<Report> GetReportAsync(HttpClient http, LessonRun run)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/rooms/{run.Code}/report");
        request.Headers.Add(GetReport.HostTokenHeader, run.Room.HostToken);
        using var response = await http.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var report = JsonSerializer.Deserialize<Report>(raw, HacekJson.Options)!;
        Assert.Empty(JsonDiff.Compare(JsonNode.Parse(raw), JsonSerializer.SerializeToNode(report, HacekJson.Options)));
        return report;
    }

    /// <summary>Non-null, within 0..1, a multiple of 0.1.</summary>
    private static void AssertShare(double? share)
    {
        Assert.NotNull(share);
        Assert.InRange(share!.Value, 0, 1);
        Assert.True(Math.Abs(share.Value * 10 - Math.Round(share.Value * 10)) < 1e-9, $"share {share} is not rounded to 0.1");
    }

    private static bool OneCharApart(string a, string b) =>
        a.Length == b.Length && a.Zip(b).Count(p => p.First != p.Second) == 1;

    private static void AssertOneCharApart(string original, string fake) =>
        Assert.True(OneCharApart(original, fake), $"'{fake}' is not one character away from '{original}'");
}
