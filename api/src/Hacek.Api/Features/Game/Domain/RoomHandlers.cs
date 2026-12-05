// Owner: integrator. The Room's command handlers (ARCHITECTURE.md "Command handlers"). Each handler validates
// first (GameException, state untouched), then mutates through the slice modules and emits through ctx.Out.
// Check order per method = contracts/fixtures/hub-errors.json: invalid (unknown player) → roomEnded (phase
// ended) → paused (where listed) → wrongPhase → the slice's specific checks.

using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Features.Game.Reveal;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Api.Features.Reports;
using Hacek.Api.Features.Rooms;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Domain;

public sealed partial class Room
{
    /// <summary>Safety bound for one pass of the quiz step machine (each step is processed at most once per
    /// round, so a handful of iterations is the real maximum).</summary>
    private const int MaxStepsPerTick = 64;

    /// <summary>Live player connections, oldest first (process memory only, rebuilt by reconnects after a
    /// restore). Keeps the informational PlayerState.Connected flag right with several tabs and enforces
    /// GameOptions.MaxConnectionsPerPlayer.</summary>
    private readonly Dictionary<string, List<string>> _playerConnections = new(StringComparer.Ordinal);

    // ───────────────────────── Shared guards ─────────────────────────

    private static void EnsureNotEnded(RoomContext ctx) =>
        Guard.Ensure(ctx.State.Phase != Phase.Ended, HubErrorCode.RoomEnded);

    private static void EnsureNotPaused(RoomContext ctx) =>
        Guard.Ensure(!ctx.State.Pause.IsPaused, HubErrorCode.Paused);

    private static void EnsurePhase(RoomContext ctx, params Phase[] phases) =>
        Guard.Ensure(phases.Contains(ctx.State.Phase), HubErrorCode.WrongPhase);

    /// <summary>The caller (unknown → invalid), then the room must not be over.</summary>
    private static PlayerState InRoomPlayer(RoomContext ctx, string playerId)
    {
        var player = ctx.Player(playerId);
        EnsureNotEnded(ctx);
        return player;
    }

    /// <summary>Gameplay input: invalid → roomEnded → paused.</summary>
    private static PlayerState GameplayPlayer(RoomContext ctx, string playerId)
    {
        var player = InRoomPlayer(ctx, playerId);
        EnsureNotPaused(ctx);
        return player;
    }

    private static bool IsAccepting(RoomState s, GameOptions o) =>
        s.Phase is Phase.Lobby or Phase.Video or Phase.Quiz && s.Players.Count < o.MaxPlayers;

    private static HashSet<string> TakenNicks(RoomState s) => new(s.Players.Select(p => p.Nick), StringComparer.Ordinal);

    // ───────────────────────── Player ─────────────────────────

    private JoinResult HandleJoin(RoomContext ctx, JoinCmd c)
    {
        var s = ctx.State;
        var req = c.Request;
        EnsureNotEnded(ctx);
        Guard.Ensure(!s.KickedSessions.Contains(req.SessionId), HubErrorCode.Kicked);

        if (s.FindBySession(req.SessionId) is { } known)
        {
            ctx.Out.AttachPlayer(c.ConnectionId, known.PlayerId);
            TrackConnection(ctx, known.PlayerId, c.ConnectionId);
            known.Connected = true;
            return JoinResultFor(ctx, known, resumed: true);
        }

        Guard.Ensure(IsAccepting(s, ctx.Options), HubErrorCode.NotAccepting);
        var isTeacher = false;
        if (req.TeacherToken is not null)
        {
            Guard.Ensure(RoomTokens.Matches(req.TeacherToken, s.TeacherTokenHash), HubErrorCode.BadToken);
            isTeacher = true;
        }

        // Validated: mutate from here on.
        var defaults = ctx.Content.Avatars.DefaultSkins;
        var player = new PlayerState
        {
            PlayerId = ctx.NewPlayerId(),
            SessionId = req.SessionId,
            Nick = NickGenerator.Next(ctx.Rng, TakenNicks(s)),
            RerollsLeft = ctx.Options.Rerolls,
            Avatar = new Avatar(AvatarKind.Skin, defaults.Count > 0 ? ctx.Rng.Pick(defaults).Id : "default-1"),
            IsTeacher = isTeacher,
            JoinedAt = ctx.Now,
            Connected = true,
            Arms = PlayerArms.Fresh(EngineConfig.Default),
        };
        s.Players.Add(player);
        s.Sessions[player.SessionId] = player.PlayerId;
        ctx.Out.AttachPlayer(c.ConnectionId, player.PlayerId);
        TrackConnection(ctx, player.PlayerId, c.ConnectionId);
        ctx.Out.ToHost(HostEvent.PlayerJoined(player.ToPublic()));

        if (s.Phase == Phase.Quiz)
        {
            Scorer.Rerank(ctx);
            if (s.Quiz is { Step: QuizStep.RoundOpen, Current: { Ended: false } round }
                && RoundFlow.AddLatePlayer(ctx, round, player))
            {
                // RoundStartedPlayer reaches the newcomer with the resync that follows the Join.
                ctx.Out.ToHost(HostEvent.AnswerCount(new AnswerCount(round.RoundId, RoundFlow.AnsweredCount(round), round.Players.Count)));
            }
        }

        return JoinResultFor(ctx, player, resumed: false);
    }

    private static JoinResult JoinResultFor(RoomContext ctx, PlayerState p, bool resumed)
    {
        var s = ctx.State;
        return new JoinResult(
            p.ToPublic(), p.RerollsLeft, [.. p.Worlds], s.Phase, s.PhaseEndsAt, s.Pause.IsPaused, ctx.Now,
            GameTexts.Rules, resumed, p.IsTeacher, s.Settings.Sound, s.Settings.TrapsEnabled);
    }

    private static RerollNickResult HandleRerollNick(RoomContext ctx, RerollNickCmd c)
    {
        var player = InRoomPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Lobby, Phase.Video);
        Guard.Ensure(player.RerollsLeft > 0, HubErrorCode.NoRerollsLeft);

        player.Nick = NickGenerator.Next(ctx.Rng, TakenNicks(ctx.State));
        player.RerollsLeft--;
        ctx.Out.ToHost(HostEvent.PlayerUpdated(player.ToPublic()));
        return new RerollNickResult(player.Nick, player.RerollsLeft);
    }

    private static SetAvatarResult HandleSetAvatar(RoomContext ctx, SetAvatarCmd c)
    {
        var player = InRoomPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Lobby, Phase.Video, Phase.Quiz);
        var avatars = ctx.Content.Avatars;
        var avatar = c.Choice switch
        {
            SkinChoice skin when avatars.IsSkin(skin.Id) => new Avatar(AvatarKind.Skin, skin.Id),
            AnimalChoice animal when avatars.IsAnimal(animal.Id) => new Avatar(AvatarKind.Animal, animal.Id),
            PhotoChoice => ProbeFlow.OnPhotoAvatar(ctx, player), // 'invalid' when traps are off (validates first)
            _ => throw Guard.Fail(HubErrorCode.Invalid),
        };

        if (avatar != player.Avatar)
        {
            player.Avatar = avatar;
            ctx.Out.ToHost(HostEvent.PlayerUpdated(player.ToPublic()));
        }
        return new SetAvatarResult(avatar);
    }

    private static Unit HandleSetWorlds(RoomContext ctx, SetWorldsCmd c)
    {
        var player = InRoomPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Lobby, Phase.Video, Phase.Quiz);
        Guard.Ensure(c.Worlds is not null && c.Worlds.Distinct().Count() == c.Worlds.Count && c.Worlds.All(Enum.IsDefined),
            HubErrorCode.Invalid);
        player.Worlds = [.. c.Worlds!];
        player.Arms.Worlds = c.Worlds!.Aggregate(0, (mask, w) => mask | (1 << (int)w));
        return Unit.Value;
    }

    private static AnswerAck HandleAnswer(RoomContext ctx, AnswerCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Quiz);
        var ack = RoundFlow.Answer(ctx, player, c.RoundId, c.Answer);
        CloseIfAllAnswered(ctx);
        return ack;
    }

    private static void CloseIfAllAnswered(RoomContext ctx)
    {
        if (!ctx.Options.CloseRoundWhenAllAnswered)
            return;
        if (ctx.State.Quiz is { Step: QuizStep.RoundOpen, Current: { Ended: false } round }
            && round.Players.Count > 0
            && RoundFlow.AnsweredCount(round) >= round.Players.Count)
        {
            round.EndsAt = ctx.Now;
            RunSteps(ctx);
        }
    }

    private static VerifyResult HandleVerify(RoomContext ctx, VerifyCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Quiz);
        return RoundFlow.Verify(ctx, player, c.RoundId, c.CardId);
    }

    private static AskFriendResult HandleAskFriend(RoomContext ctx, AskFriendCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Quiz);
        var (round, entry) = RoundFlow.RequireOpen(ctx, player.PlayerId, c.RoundId);
        return Asks.FromRound(ctx, player, round, entry);
    }

    private static RespondAskResult HandleRespondAsk(RoomContext ctx, RespondAskCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        return Asks.Respond(ctx, player, c.AskId, c.SentIt);
    }

    private static ChestItem HandleOpenChest(RoomContext ctx, OpenChestCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Quiz);
        var item = Chests.Open(ctx, player, c.ChestId, c.Slot);
        if (item is ChestProbe)
            ProbeFlow.DeliverChestProbe(ctx, player);
        return item;
    }

    private static BuyResult HandleBuy(RoomContext ctx, BuyCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        EnsurePhase(ctx, Phase.Quiz);
        return Shop.Buy(ctx, player, c.ItemId);
    }

    private static ProbeActionResult HandleProbeAction(RoomContext ctx, ProbeActionCmd c)
    {
        var player = GameplayPlayer(ctx, c.PlayerId);
        return ProbeFlow.Act(ctx, player, c.ProbeId, c.Action);
    }

    /// <summary>Never rejects: unknown player, ended room or inside the cooldown → dropped.</summary>
    private static object? HandleReact(RoomContext ctx, ReactCmd c)
    {
        var s = ctx.State;
        if (s.Phase == Phase.Ended || s.FindPlayer(c.PlayerId) is not { } player || !Enum.IsDefined(c.Emoji))
            return null;
        if (player.LastReactAt is { } last && ctx.Now - last < TimeSpan.FromSeconds(ctx.Options.ReactCooldownSeconds))
            return null;

        player.LastReactAt = ctx.Now;
        s.Emoji.Pending[c.Emoji] = s.Emoji.Pending.GetValueOrDefault(c.Emoji) + 1;
        s.Emoji.FlushAt ??= ctx.Now.AddMilliseconds(ctx.Options.EmojiFlushMs);
        return null;
    }

    /// <summary>Anonymous: only the class-level flag is stored (report), never who asked.</summary>
    private static Unit HandleHelpRequest(RoomContext ctx, HelpRequestCmd c)
    {
        InRoomPlayer(ctx, c.PlayerId);
        ctx.State.HelpRequested = true;
        return Unit.Value;
    }

    // ───────────────────────── Host ─────────────────────────

    private static HostState HandleHostJoin(RoomContext ctx, HostJoinCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        Guard.Ensure(RoomTokens.Matches(c.HostToken, s.HostTokenHash), HubErrorCode.BadToken);

        ctx.Out.AttachHost(c.ConnectionId);
        return new HostState(
            s.Code, s.Phase, s.PhaseEndsAt, s.Pause.IsPaused, VideoUrlFor(ctx), ctx.Now,
            [.. s.Players.Select(p => p.ToPublic())], s.Settings);
    }

    internal static string? VideoUrlFor(RoomContext ctx) => ctx.State.Phase == Phase.Video ? ctx.Options.VideoUrl : null;

    private static Unit HandleStartVideo(RoomContext ctx, StartVideoCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        EnsureNotPaused(ctx);
        EnsurePhase(ctx, Phase.Lobby);

        s.Phase = Phase.Video;
        s.PhaseEndsAt = ctx.Now.AddSeconds(ctx.Options.VideoSeconds);
        ctx.Out.ToHost(HostEvent.PhaseChanged(new PhaseChanged(Phase.Video, s.PhaseEndsAt, ctx.Options.VideoUrl)));
        ctx.Out.ToAllPlayers(PlayerEvent.PhaseChanged(new PhaseChanged(Phase.Video, s.PhaseEndsAt)));
        return Unit.Value;
    }

    private static Unit HandleStartQuiz(RoomContext ctx, StartQuizCmd c)
    {
        EnsureNotEnded(ctx);
        EnsureNotPaused(ctx);
        EnsurePhase(ctx, Phase.Lobby, Phase.Video);
        StartQuiz(ctx);
        return Unit.Value;
    }

    private static Unit HandlePause(RoomContext ctx, PauseCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        EnsurePhase(ctx, Phase.Video, Phase.Quiz, Phase.Reveal);
        if (s.Pause.IsPaused)
            return Unit.Value;

        s.Pause.IsPaused = true;
        s.Pause.PausedAt = ctx.Now;
        ctx.Out.ToHost(HostEvent.Paused(new Paused(true)));
        ctx.Out.ToAllPlayers(PlayerEvent.Paused(new Paused(true)));
        return Unit.Value;
    }

    private static Unit HandleResume(RoomContext ctx, ResumeCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        EnsurePhase(ctx, Phase.Video, Phase.Quiz, Phase.Reveal);
        if (!s.Pause.IsPaused)
            return Unit.Value;

        var pausedAt = s.Pause.PausedAt ?? ctx.Now;
        var delta = ctx.Now - pausedAt;
        if (delta < TimeSpan.Zero)
            delta = TimeSpan.Zero;
        Deadlines.ShiftForPause(s, delta, pausedAt);
        s.Pause.TotalPausedMs += (long)delta.TotalMilliseconds;
        s.Pause.IsPaused = false;
        s.Pause.PausedAt = null;

        ctx.Out.ToHost(HostEvent.Paused(new Paused(false)));
        ctx.Out.ToAllPlayers(PlayerEvent.Paused(new Paused(false)));
        foreach (var e in Resync.ForHost(ctx))
            ctx.Out.ToHost(e);
        foreach (var player in s.Players)
        {
            foreach (var e in Resync.ForPlayer(ctx, player))
                ctx.Out.ToPlayer(player.PlayerId, e);
        }
        return Unit.Value;
    }

    private static Unit HandleSkipRound(RoomContext ctx, SkipRoundCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        EnsureNotPaused(ctx);
        EnsurePhase(ctx, Phase.Quiz);

        var q = s.Quiz;
        if (q is { Step: QuizStep.RoundOpen, Current: { Ended: false } round })
            round.EndsAt = ctx.Now;
        else if (q.Step is QuizStep.Results or QuizStep.Gap || q.StepEndsAt is not null)
            q.StepEndsAt = ctx.Now;
        RunSteps(ctx);
        return Unit.Value;
    }

    private static Unit HandleRevealNow(RoomContext ctx, RevealNowCmd c)
    {
        EnsureNotEnded(ctx);
        EnsureNotPaused(ctx);
        EnsurePhase(ctx, Phase.Quiz);
        EnterReveal(ctx);
        return Unit.Value;
    }

    private static Unit HandleStartWarm(RoomContext ctx, StartWarmCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        EnsureNotPaused(ctx);
        EnsurePhase(ctx, Phase.Reveal);

        s.Phase = Phase.Warm;
        s.PhaseEndsAt = null;
        SendPhase(ctx);
        return Unit.Value;
    }

    private Unit HandleKick(RoomContext ctx, KickCmd c)
    {
        var s = ctx.State;
        EnsureNotEnded(ctx);
        var player = ctx.Player(c.PlayerId);

        // Validated: mutate from here on.
        var id = player.PlayerId;
        s.Players.Remove(player);
        s.Sessions.Remove(player.SessionId);
        s.KickedSessions.Add(player.SessionId);
        _playerConnections.Remove(id);

        var openRound = s.Quiz.Current is { Ended: false } r ? r : null;
        if (openRound is not null)
        {
            openRound.Players.Remove(id);
            openRound.Teams?.Remove(id);
        }
        ProbeFlow.OnPlayerRemoved(ctx, id);
        Asks.OnPlayerRemoved(ctx, id);
        s.Chests.RemoveAll(ch => ch.PlayerId == id);

        ctx.Out.ToPlayer(id, PlayerEvent.Kicked());
        ctx.Out.DetachPlayer(id);
        ctx.Out.ToHost(HostEvent.PlayerLeft(new PlayerLeft(id)));
        if (openRound is not null)
        {
            ctx.Out.ToHost(HostEvent.AnswerCount(new AnswerCount(openRound.RoundId, RoundFlow.AnsweredCount(openRound), openRound.Players.Count)));
            CloseIfAllAnswered(ctx);
        }
        return Unit.Value;
    }

    /// <summary>api/CLAUDE.md "Lifetime": EndLesson disposes the room and deletes its Redis keys (root rule 1:
    /// child data is deleted when the lesson ends). Everyone gets PhaseChanged{ended} first; only the class-aggregate
    /// report (no names, no ids) outlives the room, frozen in the registry for the teacher's GET …/report.</summary>
    private static Unit HandleEndLesson(RoomContext ctx, EndLessonCmd c)
    {
        var s = ctx.State;
        if (s.Phase == Phase.Ended)
        {
            // A restored old snapshot that was already 'ended'.
            ctx.ClosingReport = ReportBuilder.Build(s, ctx.Now);
            ctx.CloseRequested = true;
            return Unit.Value;
        }

        // The open round is discarded (no scoring); the hidden layer and every offer are closed.
        if (s.Quiz.Current is { Ended: false })
            s.Quiz.Current = null;
        if (s.Phase == Phase.Quiz || s.Probes.Open.Count > 0 || s.Asks.Count > 0)
        {
            ProbeFlow.CloseAll(ctx);
            Asks.CloseAll(ctx);
        }
        s.Chests.Clear();
        s.Quiz.Step = QuizStep.None;
        s.Quiz.StepEndsAt = null;
        s.Emoji.Pending.Clear();
        s.Emoji.FlushAt = null;
        s.Pause.IsPaused = false;
        s.Pause.PausedAt = null;

        s.Phase = Phase.Ended;
        s.PhaseEndsAt = null;
        s.EndedAt = ctx.Now;
        SendPhase(ctx);
        ctx.ClosingReport = ReportBuilder.Build(s, ctx.Now);
        ctx.CloseRequested = true;
        return Unit.Value;
    }

    // ───────────────────────── System ─────────────────────────

    private static object? HandleTick(RoomContext ctx, TickCmd c)
    {
        var s = ctx.State;
        // 1. Lifetime (also while paused).
        if (ctx.Now >= s.ExpiresAt || (s.EndedAt is { } ended && ctx.Now >= ended.AddMinutes(ctx.Options.EndedLingerMinutes)))
        {
            ctx.CloseRequested = true;
            return null;
        }

        // 2. A paused room only waits for its lifetime deadlines.
        if (s.Pause.IsPaused)
            return null;

        // 3. EmojiBurst batching.
        if (s.Emoji.FlushAt is { } flush && flush <= ctx.Now)
        {
            foreach (var (emoji, count) in s.Emoji.Pending.OrderBy(kv => kv.Key))
            {
                if (count > 0)
                    ctx.Out.ToHost(HostEvent.EmojiBurst(new EmojiBurst(emoji, count)));
            }
            s.Emoji.Pending.Clear();
            s.Emoji.FlushAt = null;
        }

        // 4. Offers.
        Asks.ExpireDue(ctx);
        Chests.ExpireDue(ctx);

        // 5. Video → quiz.
        if (s.Phase == Phase.Video && s.PhaseEndsAt is { } videoEnd && videoEnd <= ctx.Now)
            StartQuiz(ctx);

        // 6. Quiz: hard reveal, else the step machine.
        if (s.Phase == Phase.Quiz)
        {
            if (s.Quiz.HardRevealAt is { } hard && hard <= ctx.Now)
                EnterReveal(ctx);
            else
                RunSteps(ctx);
        }

        // 7. The hidden layer.
        if (s.Phase == Phase.Quiz)
            ProbeFlow.OnTick(ctx);
        return null;
    }

    private static object? HandleResync(RoomContext ctx, ResyncConnectionCmd c)
    {
        if (c.Role == ConnectionRole.Host)
        {
            foreach (var e in Resync.ForHost(ctx))
                ctx.Out.ToHostConnection(c.ConnectionId, e);
        }
        else if (c.PlayerId is { } id && ctx.State.FindPlayer(id) is { } player)
        {
            foreach (var e in Resync.ForPlayer(ctx, player))
                ctx.Out.ToPlayerConnection(c.ConnectionId, e);
        }
        return null;
    }

    /// <summary>The player comes from the hub's map entry, or (a Join that was still queued when the socket
    /// dropped: the hub knew no player yet) from this room's own connection records.</summary>
    private object? HandleDisconnected(RoomContext ctx, DisconnectedCmd c)
    {
        if (c.Role != ConnectionRole.Player)
            return null;
        var id = c.PlayerId
                 ?? _playerConnections.FirstOrDefault(kv => kv.Value.Contains(c.ConnectionId, StringComparer.Ordinal)).Key;
        if (id is null || ctx.State.FindPlayer(id) is not { } player)
            return null;
        if (_playerConnections.TryGetValue(id, out var connections))
        {
            connections.Remove(c.ConnectionId);
            if (connections.Count > 0)
                return null;
            _playerConnections.Remove(id);
        }
        player.Connected = false;
        return null;
    }

    private static RoomInfo HandleGetRoomInfo(RoomContext ctx, GetRoomInfoCmd c)
    {
        var s = ctx.State;
        return new RoomInfo(s.Code, s.Phase, s.Players.Count, IsAccepting(s, ctx.Options));
    }

    private static Report HandleGetReport(RoomContext ctx, GetReportCmd c)
    {
        var s = ctx.State;
        Guard.Ensure(RoomTokens.Matches(c.HostToken, s.HostTokenHash), HubErrorCode.BadToken);
        EnsurePhase(ctx, Phase.Reveal, Phase.Warm, Phase.Ended);
        return ReportBuilder.Build(s, ctx.Now);
    }

    /// <summary>Records the connection (newest last). Over the per-player cap the oldest connection is detached:
    /// N tabs must not multiply a player's hub budget or grow the maps without bound.</summary>
    private void TrackConnection(RoomContext ctx, string playerId, string connectionId)
    {
        if (!_playerConnections.TryGetValue(playerId, out var list))
            _playerConnections[playerId] = list = [];
        list.Remove(connectionId);
        list.Add(connectionId);
        var max = Math.Max(1, ctx.Options.MaxConnectionsPerPlayer);
        while (list.Count > max)
        {
            var oldest = list[0];
            list.RemoveAt(0);
            ctx.Out.DetachConnection(oldest, playerId);
        }
    }

    // ───────────────────────── Lesson flow ─────────────────────────

    /// <summary>PhaseChanged{phase, PhaseEndsAt} to the host (videoUrl in video) and every player.</summary>
    private static void SendPhase(RoomContext ctx)
    {
        var s = ctx.State;
        ctx.Out.ToHost(HostEvent.PhaseChanged(new PhaseChanged(s.Phase, s.PhaseEndsAt, VideoUrlFor(ctx))));
        ctx.Out.ToAllPlayers(PlayerEvent.PhaseChanged(new PhaseChanged(s.Phase, s.PhaseEndsAt)));
    }

    private static void StartQuiz(RoomContext ctx)
    {
        var s = ctx.State;
        var q = s.Quiz;
        s.Phase = Phase.Quiz;
        q.StartedAt = ctx.Now;
        q.HardRevealAt = ctx.Now.AddMinutes(s.Settings.QuizMinutes);
        s.PhaseEndsAt = q.HardRevealAt;
        q.Plan = LessonScheduler.BuildPlan(s.Settings, ctx.Options, ctx.Rng);
        q.NextPlanIndex = 0;
        q.Current = null;
        q.Step = QuizStep.Intro;
        q.StepEndsAt = ctx.Now.AddMilliseconds(ctx.Options.IntroMs);
        Scorer.Rerank(ctx);
        ProbeFlow.OnQuizStarted(ctx);
        SendPhase(ctx);
    }

    /// <summary>Processes every quiz step that is due at ctx.Now (ARCHITECTURE.md "Tick" step 6).</summary>
    private static void RunSteps(RoomContext ctx)
    {
        var s = ctx.State;
        var q = s.Quiz;
        for (var i = 0; i < MaxStepsPerTick && s.Phase == Phase.Quiz; i++)
        {
            var due = q.StepEndsAt is { } end && end <= ctx.Now;
            switch (q.Step)
            {
                case QuizStep.Intro when due:
                case QuizStep.ShopGap when due:
                    StartNextRound(ctx);
                    continue;
                case QuizStep.RoundOpen when q.Current is { Ended: false } round && round.EndsAt <= ctx.Now:
                    CloseRound(ctx, round);
                    continue;
                case QuizStep.RoundOpen when q.Current is null or { Ended: true }:
                    // Defensive: a RoundOpen step without an open round moves on.
                    q.Step = QuizStep.Gap;
                    q.StepEndsAt = ctx.Now;
                    continue;
                case QuizStep.Results when due:
                {
                    var board = Scorer.Leaderboard(s);
                    ctx.Out.ToHost(HostEvent.Leaderboard(board));
                    ctx.Out.ToAllPlayers(PlayerEvent.Leaderboard(board));
                    // From the Results deadline (shifted by a pause), not from the round's EndedAt (never shifted):
                    // a pause during Results must not eat the gap and the chest window.
                    var resultsEnd = q.StepEndsAt ?? ctx.Now;
                    q.Step = QuizStep.Gap;
                    var gapEnd = resultsEnd.AddMilliseconds(Math.Max(0, ctx.Options.GapMs - ctx.Options.ResultsMs));
                    q.StepEndsAt = gapEnd > ctx.Now ? gapEnd : ctx.Now;
                    continue;
                }
                case QuizStep.Gap when due:
                    if (ShopAfterCurrent(s))
                        OpenShop(ctx);
                    else
                        StartNextRound(ctx);
                    continue;
                case QuizStep.Shop when due:
                    ctx.Out.ToHost(HostEvent.ShopClosed());
                    ctx.Out.ToAllPlayers(PlayerEvent.ShopClosed());
                    q.Step = QuizStep.ShopGap;
                    q.StepEndsAt = ctx.Now.AddMilliseconds(ctx.Options.ShopGapMs);
                    continue;
                case QuizStep.Done:
                    EnterReveal(ctx);
                    continue;
            }
            break;
        }
    }

    private static bool ShopAfterCurrent(RoomState s) =>
        s.Quiz.Current is { } round && s.Quiz.Plan.Rounds.Find(r => r.Index == round.Index) is { ShopAfter: true };

    private static void OpenShop(RoomContext ctx)
    {
        var q = ctx.State.Quiz;
        var endsAt = ctx.Now.AddSeconds(ctx.Options.ShopSeconds);
        q.Step = QuizStep.Shop;
        q.StepEndsAt = endsAt;
        ctx.Out.ToHost(HostEvent.ShopOpened(new ShopOpenedHost(endsAt)));
        ctx.Out.ToAllPlayers(PlayerEvent.ShopOpened(new ShopOpenedPlayer(Shop.Items(ctx.Options), endsAt)));
    }

    /// <summary>The next planned round if it fits before the hard reveal; otherwise the reveal.</summary>
    private static void StartNextRound(RoomContext ctx)
    {
        var s = ctx.State;
        var q = s.Quiz;
        if (q.NextPlanIndex < q.Plan.Rounds.Count && q.HardRevealAt is { } hard)
        {
            var slot = q.Plan.Rounds[q.NextPlanIndex];
            if (LessonScheduler.Fits(ctx.Now, slot.Kind, hard, ctx.Options))
            {
                // Last round's chest offers end when the next round starts.
                s.Chests.Clear();
                var round = RoundFlow.Start(ctx, slot);
                q.Current = round;
                q.NextPlanIndex++;
                q.Step = QuizStep.RoundOpen;
                q.StepEndsAt = null;
                ctx.Out.ToHost(HostEvent.RoundStartedHost(RoundViews.StartedHost(round)));
                foreach (var player in Participants(s, round))
                    ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.RoundStartedPlayer(RoundViews.StartedPlayer(round, player, ctx.Options)));
                return;
            }
        }
        EnterReveal(ctx);
    }

    /// <summary>Normal close: scoring, RoundEnded* to host and each participant, Results step, rank-up hint to
    /// the probe scheduler.</summary>
    private static void CloseRound(RoomContext ctx, RoundState round)
    {
        var q = ctx.State.Quiz;
        var close = RoundFlow.Close(ctx, round);
        SendRoundEnded(ctx, round);
        q.Step = QuizStep.Results;
        q.StepEndsAt = ctx.Options.WaitForHostAfterRound ? null : ctx.Now.AddMilliseconds(ctx.Options.ResultsMs);
        ProbeFlow.OnRanksImproved(ctx, close.RankImprovedPlayerIds);
    }

    private static void SendRoundEnded(RoomContext ctx, RoundState round)
    {
        var s = ctx.State;
        ctx.Out.ToHost(HostEvent.RoundEndedHost(RoundViews.EndedHost(round, s)));
        foreach (var player in Participants(s, round))
            ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.RoundEndedPlayer(RoundViews.EndedPlayer(round, player, s)));
    }

    /// <summary>Players still in the room who take part in the round, in join order.</summary>
    internal static IEnumerable<PlayerState> Participants(RoomState s, RoundState round) =>
        s.Players.Where(p => round.Players.ContainsKey(p.PlayerId));

    /// <summary>quiz → reveal (RevealNow, hard reveal, plan exhausted). Closes an open round normally (without
    /// chest offers: the quiz is over), an open shop, every probe and ask; builds and sends the reveal once.</summary>
    private static void EnterReveal(RoomContext ctx)
    {
        var s = ctx.State;
        var q = s.Quiz;
        if (q.Current is { Ended: false } round)
        {
            RoundFlow.Close(ctx, round);
            s.Chests.Clear();
            SendRoundEnded(ctx, round);
        }
        if (q.Step == QuizStep.Shop)
        {
            ctx.Out.ToHost(HostEvent.ShopClosed());
            ctx.Out.ToAllPlayers(PlayerEvent.ShopClosed());
        }

        ProbeFlow.CloseAll(ctx);
        Asks.CloseAll(ctx);
        s.Chests.Clear();
        q.Step = QuizStep.None;
        q.StepEndsAt = null;

        s.Phase = Phase.Reveal;
        s.PhaseEndsAt = null;
        SendPhase(ctx);

        s.Reveal = RevealBuilder.Build(ctx);
        // Engines that learn across lessons take an anonymous class aggregate (≥ 10 students) here, once.
        ctx.Engine.LessonEnded([.. s.Students().Select(p => p.Arms)]);
        ctx.Out.ToHost(HostEvent.RevealHost(s.Reveal.Host));
        foreach (var player in s.Players)
        {
            if (s.Reveal.Players.TryGetValue(player.PlayerId, out var deck))
                ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.RevealPlayer(deck));
        }
    }
}
