// Owner: rounds-scoring. Pure (no ASP.NET). Semantics: ARCHITECTURE.md "Rounds".

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Rounds;

/// <summary>Result of closing a round, for the integrator (probe scheduler hint).</summary>
/// <param name="RankImprovedPlayerIds">Players whose rank improved in the re-ranking done at close.</param>
public sealed record RoundClose(IReadOnlyList<string> RankImprovedPlayerIds);

/// <summary>Round lifecycle and per-player round inputs. Called only from Room handlers.</summary>
public static class RoundFlow
{
    private static readonly TeamColor[] TeamColors = Enum.GetValues<TeamColor>();

    /// <summary>Builds the round for <paramref name="slot"/> at ctx.Now: id, window (LessonScheduler.Window),
    /// content + answer key (common: one scenario; personal: engine pick per player via RoundBuilder), cards,
    /// teams. Participants = every current player. Marks scenarios seen. Does NOT emit: the integrator sends
    /// RoundViews. (Chests offered last round expire at about this moment via Chests.ExpireDue, which the Tick
    /// runs before the step machine.) A common round whose kind has no playable content is played as tapFlag
    /// (round.Kind follows the content).</summary>
    public static RoundState Start(RoomContext ctx, PlannedRound slot)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(slot);
        var state = ctx.State;
        var kind = slot.Kind;
        var mode = kind == RoundKind.Domain ? RoundMode.Personal : slot.Mode;
        var (unlockAt, endsAt) = LessonScheduler.Window(ctx.Now, kind, ctx.Options);

        var round = new RoundState
        {
            RoundId = ctx.NewRoundId(),
            Index = slot.Index,
            Total = state.Quiz.Plan.Rounds.Count,
            Kind = kind,
            Mode = mode,
            Modifiers = [.. slot.Modifiers],
            SecretLabel = slot.SecretLabel,
            StartedAt = ctx.Now,
            UnlockAt = unlockAt,
            EndsAt = endsAt,
            WindowMs = (long)(endsAt - unlockAt).TotalMilliseconds,
        };

        if (mode == RoundMode.Common)
        {
            var (content, key) = RoundBuilder.BuildCommon(ctx, kind);
            round.CommonContent = content;
            round.CommonKey = key;
            round.Kind = AnswerEvaluator.KindOf(content);
            foreach (var id in key.ScenarioIds)
                state.Quiz.SeenCommonScenarioIds.Add(id);
            foreach (var player in state.Players)
            {
                foreach (var id in key.ScenarioIds)
                    player.SeenScenarioIds.Add(id);
                round.Players[player.PlayerId] = new PlayerRoundState();
            }
        }
        else
        {
            var cls = ctx.ClassStats();
            foreach (var player in state.Players)
                round.Players[player.PlayerId] = RoundBuilder.BuildPersonal(ctx, kind, player, cls);
        }

        if (round.Kind == RoundKind.Team)
        {
            var ids = state.Players.Select(p => p.PlayerId).ToList();
            ctx.Rng.Shuffle(ids);
            round.Teams = [];
            for (var i = 0; i < ids.Count; i++)
                round.Teams[ids[i]] = TeamColors[i % TeamColors.Length];
        }

        return round;
    }

    /// <summary>A player who joined while the round is open, if ≥ LateJoinCutoffSeconds remain: adds an entry
    /// (personal content built for them; team rounds: the smallest team). Returns false when too late (they wait
    /// for the next round). Already a participant → true.</summary>
    public static bool AddLatePlayer(RoomContext ctx, RoundState round, PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(player);
        if (round.Players.ContainsKey(player.PlayerId))
            return true;
        if (round.Ended || round.EndsAt - ctx.Now < TimeSpan.FromSeconds(ctx.Options.LateJoinCutoffSeconds))
            return false;

        if (round.Mode == RoundMode.Common)
        {
            foreach (var id in round.CommonKey?.ScenarioIds ?? [])
                player.SeenScenarioIds.Add(id);
            round.Players[player.PlayerId] = new PlayerRoundState();
        }
        else
            round.Players[player.PlayerId] = RoundBuilder.BuildPersonal(ctx, round.Kind, player);

        if (round.Teams is not null)
        {
            var smallest = TeamColors.OrderBy(c => round.Teams.Values.Count(v => v == c)).ThenBy(c => c).First();
            round.Teams[player.PlayerId] = smallest;
        }

        return true;
    }

    /// <summary>The open round and the caller's entry, or: WrongPhase (not quiz / no round), RoundOver (stale
    /// roundId, ended, or Now ≥ EndsAt), Invalid (player not a participant).</summary>
    public static (RoundState Round, PlayerRoundState Entry) RequireOpen(RoomContext ctx, string playerId, string roundId)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var round = ctx.State.Quiz.Current;
        Guard.Ensure(ctx.State.Phase == Phase.Quiz && round is not null, HubErrorCode.WrongPhase);
        Guard.Ensure(round!.RoundId == roundId && !round.Ended && ctx.Now < round.EndsAt, HubErrorCode.RoundOver);
        Guard.Ensure(playerId is not null && round.Players.TryGetValue(playerId, out _), HubErrorCode.Invalid);
        return (round, round.Players[playerId!]);
    }

    /// <summary>
    /// Validates and records one submission. Order of checks: RequireOpen → NotUnlocked (Now &lt; UnlockAt) →
    /// Locked (LockedUntil &gt; Now) → AlreadyAnswered (Final) → Invalid (answer kind ≠ round kind, unknown
    /// zone/option/item/card id, blitz marks not exactly one per card, bet percent outside 0..100).
    /// Then: grades it (AnswerEvaluator), updates the wrong streak (shield absorbs one wrong; 3 wrong → Locked
    /// for LockMs, emits Locked + Inventory when a shield was used), marks Final for domain/bet/blitz, emits
    /// AnswerCount to the host when the number of answered participants changed. Ack never reveals correctness.
    /// </summary>
    public static AnswerAck Answer(RoomContext ctx, PlayerState player, string roundId, Answer answer)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        var (round, entry) = RequireOpen(ctx, player.PlayerId, roundId);
        Guard.Ensure(ctx.Now >= round.UnlockAt, HubErrorCode.NotUnlocked);
        Guard.Ensure(player.LockedUntil is not { } until || until <= ctx.Now, HubErrorCode.Locked);
        Guard.Ensure(!entry.Final, HubErrorCode.AlreadyAnswered);
        var content = round.ContentFor(entry);
        var kind = AnswerEvaluator.KindOf(content);
        Guard.Ensure(answer is not null && AnswerEvaluator.IsWellFormed(kind, content, answer), HubErrorCode.Invalid);

        // Validated: mutate from here on.
        var answeredBefore = AnsweredCount(round);
        var correct = AnswerEvaluator.IsCorrect(round.KeyFor(entry), answer!);
        Record(entry, new Submission
        {
            At = ctx.Now,
            Answer = answer!,
            Correct = correct,
            RemainingMs = Math.Max(0, (long)(round.EndsAt - ctx.Now).TotalMilliseconds),
        });
        var final = AnswerEvaluator.IsFinalKind(kind);
        if (final)
            entry.Final = true;

        if (correct)
            player.WrongStreak = 0;
        else if (player.Inventory.Shields > 0)
        {
            player.Inventory.Shields--;
            ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Inventory(player.Inventory.ToContract()));
        }
        else
        {
            player.WrongStreak++;
            if (player.WrongStreak >= ctx.Options.WrongStreakToLock)
            {
                player.LockedUntil = ctx.Now.AddMilliseconds(ctx.Options.LockMs);
                player.WrongStreak = 0;
                ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Locked(new Locked(player.LockedUntil.Value, LockReason.WrongStreak)));
            }
        }

        var answeredAfter = AnsweredCount(round);
        if (answeredAfter != answeredBefore)
            ctx.Out.ToHost(HostEvent.AnswerCount(new AnswerCount(round.RoundId, answeredAfter, round.Players.Count)));

        return new AnswerAck(final);
    }

    /// <summary>Records the verify (VerifiedAt / VerifiedCardIds) and returns the real sender + hint from the key.
    /// Invalid: domain round (canVerify false), cardId given outside blitz, missing/unknown cardId in blitz.</summary>
    public static VerifyResult Verify(RoomContext ctx, PlayerState player, string roundId, string? cardId)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(player);
        var (round, entry) = RequireOpen(ctx, player.PlayerId, roundId);
        var key = round.KeyFor(entry);
        var kind = AnswerEvaluator.KindOf(round.ContentFor(entry));
        Guard.Ensure(kind != RoundKind.Domain, HubErrorCode.Invalid);

        if (kind == RoundKind.Blitz)
        {
            var card = cardId is null ? null : key.Cards?.Find(c => c.CardId == cardId);
            Guard.Ensure(card is not null, HubErrorCode.Invalid);
            if (!entry.VerifiedCardIds.Contains(card!.CardId))
                entry.VerifiedCardIds.Add(card.CardId);
            entry.VerifiedAt ??= ctx.Now;
            return card.Verify;
        }

        Guard.Ensure(cardId is null && key.Verify is not null, HubErrorCode.Invalid);
        entry.VerifiedAt ??= ctx.Now;
        return key.Verify!;
    }

    /// <summary>
    /// Closes the round at ctx.Now: per participant result (correct/wrong/timeout), points (Scorer), engine quiz
    /// updates (weight 0.5, outcome per ARCHITECTURE.md "Quiz → engine outcome"), QuizLog, team scores + team
    /// bonus, chest offers (Chests.MaybeOffer), RoundSummary into History, Scorer.Rerank. Sets Ended/EndedAt.
    /// Does NOT emit: the integrator sends RoundViews.EndedHost/EndedPlayer.
    /// </summary>
    public static RoundClose Close(RoomContext ctx, RoundState round)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(round);
        var state = ctx.State;
        round.Ended = true;
        round.EndedAt = ctx.Now;

        // Participants still in the room, in join order (deterministic).
        var participants = state.Players
            .Where(p => round.Players.ContainsKey(p.PlayerId))
            .Select(p => (Player: p, Entry: round.Players[p.PlayerId]))
            .ToList();

        foreach (var (player, entry) in participants)
            Grade(ctx, round, player, entry);

        if (round.Teams is not null)
            ScoreTeams(ctx, round, participants);

        foreach (var (player, entry) in participants)
            entry.ChestId = Chests.MaybeOffer(ctx, round, player, entry.Result == RoundResult.Correct)?.ChestId;

        state.Quiz.History.Add(new RoundSummary
        {
            RoundId = round.RoundId,
            Index = round.Index,
            Kind = round.Kind,
            Mode = round.Mode,
            StartedAt = round.StartedAt,
            EndedAt = ctx.Now,
            Answered = AnsweredCount(round),
            Players = round.Players.Count,
        });

        return new RoundClose(Scorer.Rerank(ctx));
    }

    /// <summary>Appends a submission, keeping only the last <see cref="PlayerRoundState.MaxSubmissions"/>. The
    /// previous last one becomes "prior": a wrong one sets <see cref="PlayerRoundState.PriorWrong"/>.</summary>
    internal static void Record(PlayerRoundState entry, Submission submission)
    {
        if (entry.Submissions.Count > 0 && !entry.Submissions[^1].Correct)
            entry.PriorWrong = true;
        entry.Submissions.Add(submission);
        var excess = entry.Submissions.Count - PlayerRoundState.MaxSubmissions;
        if (excess > 0)
            entry.Submissions.RemoveRange(0, excess);
    }

    /// <summary>Participants with at least one submission.</summary>
    public static int AnsweredCount(RoundState round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return round.Players.Values.Count(e => e.Submissions.Count > 0);
    }

    private static void Grade(RoomContext ctx, RoundState round, PlayerState player, PlayerRoundState entry)
    {
        var o = ctx.Options;
        var key = round.KeyFor(entry);
        var content = round.ContentFor(entry);
        var kind = AnswerEvaluator.KindOf(content);
        var multiplier = entry.Card?.Multiplier ?? 1;
        var streakBefore = player.CorrectStreak;

        if (entry.Submissions.Count == 0)
        {
            entry.Result = RoundResult.Timeout;
            entry.PointsGained = 0;
            player.CorrectStreak = 0;
            return;
        }

        var last = entry.Submissions[^1];
        var remaining = Remaining(round, last);
        var verified = AnswerEvaluator.VerifiedBefore(entry, last.At);
        int points;
        bool correct;

        if (kind == RoundKind.Blitz && last.Answer is SwipeAnswer swipe && key.Cards is { Count: > 0 } cards)
        {
            var results = AnswerEvaluator.CardResults(key, swipe);
            entry.CardResults = new Dictionary<string, bool>(results);
            correct = results.Values.All(r => r);
            var x2 = correct && UseX2(ctx, player);
            points = 0;
            foreach (var card in cards.Where(c => results.TryGetValue(c.CardId, out var r) && r))
            {
                var cardVerified = entry.VerifiedCardIds.Contains(card.CardId) && entry.VerifiedAt is { } v && v <= last.At;
                points += Scorer.RoundPoints(
                    new ScoreInput(true, remaining, cardVerified, multiplier, streakBefore, x2, 1.0 / cards.Count), o);
            }
        }
        else if (kind == RoundKind.Bet && last.Answer is BetAnswer bet)
        {
            correct = last.Correct;
            points = Scorer.BetPoints(correct, bet.Percent, player.Score, o);
            if (correct)
            {
                // Decision: the difficulty card, x2 and the verify bonus apply to a won bet as well, so
                // verifying stays the best strategy in every kind.
                var x2 = UseX2(ctx, player);
                var bonus = verified ? (int)Math.Round(o.VerifyBonusShare * o.BasePoints, MidpointRounding.AwayFromZero) : 0;
                points = (points + bonus) * Math.Max(1, multiplier) * (x2 ? 2 : 1);
            }
        }
        else
        {
            correct = last.Correct;
            var x2 = correct && UseX2(ctx, player);
            points = Scorer.RoundPoints(new ScoreInput(correct, remaining, verified, multiplier, streakBefore, x2), o);
        }

        entry.Result = correct ? RoundResult.Correct : RoundResult.Wrong;
        entry.PointsGained = Scorer.Award(player, points);
        player.CorrectStreak = correct ? streakBefore + 1 : 0;

        // Engine (discrete outcomes only, scam keys only).
        if (key.Cards is not null)
        {
            foreach (var (trigger, outcome) in AnswerEvaluator.BlitzOutcomes(key, entry))
                UpdateEngine(ctx, player, round, trigger, outcome, entry.Level);
        }
        else if (key.Trigger is { } trigger && AnswerEvaluator.QuizOutcome(key, entry, content) is { } outcome)
            UpdateEngine(ctx, player, round, trigger, outcome, entry.Level);
    }

    private static void ScoreTeams(RoomContext ctx, RoundState round, List<(PlayerState Player, PlayerRoundState Entry)> participants)
    {
        var teams = round.Teams!;
        var scores = new Dictionary<TeamColor, int>();
        foreach (var (player, entry) in participants)
        {
            if (!teams.TryGetValue(player.PlayerId, out var team))
                continue;
            scores[team] = scores.GetValueOrDefault(team) + Math.Max(0, entry.PointsGained);
        }

        foreach (var color in teams.Values.Distinct())
            scores.TryAdd(color, 0);
        round.TeamScores = scores.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key, kv => kv.Value);

        var best = scores.Count == 0 ? 0 : scores.Values.Max();
        if (best <= 0)
            return;
        foreach (var (player, entry) in participants)
        {
            if (teams.TryGetValue(player.PlayerId, out var team) && scores[team] == best)
                entry.PointsGained += Scorer.Award(player, ctx.Options.TeamBonus);
        }
    }

    private static bool UseX2(RoomContext ctx, PlayerState player)
    {
        if (player.Inventory.X2 <= 0)
            return false;
        player.Inventory.X2--;
        ctx.Out.ToPlayer(player.PlayerId, PlayerEvent.Inventory(player.Inventory.ToContract()));
        return true;
    }

    private static void UpdateEngine(RoomContext ctx, PlayerState player, RoundState round, Trigger trigger, Outcome outcome, int level)
    {
        // The scenario's content level (1 obvious … 3 subtle) is content metadata, not a measurement of the child.
        ctx.Engine.Update(player.Arms, (Arm)trigger, outcome, EngineConstants.QuizWeight, level);
        player.QuizLog.Add(new QuizEvent { At = ctx.Now, RoundId = round.RoundId, Trigger = trigger, Outcome = outcome });
    }

    /// <summary>Share of the answer window left at the submission, clamped to 0..1: active time left (recorded
    /// at submission, so pauses neither inflate nor deflate it) over the fixed window length. Snapshots from
    /// before those fields: (EndsAt − answer time) / (EndsAt − UnlockAt).</summary>
    private static double Remaining(RoundState round, Submission submission)
    {
        if (submission.RemainingMs is { } left && round.WindowMs > 0)
            return Math.Clamp((double)left / round.WindowMs, 0, 1);
        var window = (round.EndsAt - round.UnlockAt).TotalMilliseconds;
        if (window <= 0)
            return 0;
        return Math.Clamp((round.EndsAt - submission.At).TotalMilliseconds / window, 0, 1);
    }
}
