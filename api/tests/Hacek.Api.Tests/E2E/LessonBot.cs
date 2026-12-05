using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Microsoft.AspNetCore.SignalR;

namespace Hacek.Api.Tests.E2E;

/// <summary>How a bot plays.</summary>
public enum Style
{
    /// <summary>The teacher (teacherToken): right answers, falls for every probe, clicks the photo tile.</summary>
    Teacher,
    /// <summary>Always right, dismisses probes, buys in the shop.</summary>
    Correct,
    /// <summary>Verifies before answering, asks on gifts, waits out lags.</summary>
    Verifier,
    /// <summary>Always wrong, falls for every probe, says "I sent it" to asks.</summary>
    Wrong,
    /// <summary>Three wrong submissions in one round → Locked; then changes to the right answer.</summary>
    Locker,
    /// <summary>Alternates right/wrong; cycles probe reactions (fall, resist, verify, ignore).</summary>
    Mixed,
    /// <summary>Right answers, never reacts to probes or asks (everything expires).</summary>
    Ignorer,
    /// <summary>A student who clicks the photo tile; mixed probe reactions.</summary>
    Photo,
    /// <summary>Disconnects mid-round and resumes with the same sessionId.</summary>
    Reconnector,
    /// <summary>Gets kicked by the host.</summary>
    Kicked,
    /// <summary>Uses AskFriend whenever a classmate is behind the sender.</summary>
    Asker,
    /// <summary>Wrong first, then changes to the right answer (PARTIAL) in changeable rounds.</summary>
    Changer,
}

/// <summary>One simulated player. Reads its own events, keeps a minimal client view and acts once per virtual
/// second. Answer keys come from the room snapshot (the test's god view), never from the wire.</summary>
public sealed class LessonBot(int index, Style style, string sessionId, E2EClient client)
{
    private int _cursor;
    private int _probeReactions;
    private int _roundsAnswered;
    private readonly HashSet<string> _changerStarted = new(StringComparer.Ordinal);

    public int Index { get; } = index;
    public Style Style { get; } = style;
    public string SessionId { get; } = sessionId;
    public E2EClient Client { get; private set; } = client;
    public List<E2EClient> Clients { get; } = [client];
    public string PlayerId { get; set; } = "";
    public string Nick { get; set; } = "";
    public bool IsTeacher => Style == Style.Teacher;

    // ── Client view ──
    public Phase Phase { get; private set; } = Phase.Lobby;
    public bool Paused { get; private set; }
    public bool Kicked { get; private set; }
    public bool Offline { get; set; }
    public RoundStartedPlayer? Round { get; private set; }
    public HashSet<string> Answered { get; } = new(StringComparer.Ordinal);
    public string? PendingChest { get; private set; }
    public List<string> ChestsOffered { get; } = [];
    public bool ShopOpen { get; private set; }
    private bool _bought;
    private bool _cheapVerify;
    public bool CheapVerifyBought { get; private set; }
    public Dictionary<string, (Probe Probe, DateTimeOffset At)> OpenProbes { get; } = new(StringComparer.Ordinal);
    /// <summary>Every distinct probe this player received, with its first arrival time.</summary>
    public List<(Probe Probe, DateTimeOffset At)> ProbesReceived { get; } = [];
    public HashSet<string> ProbesClosedByServer { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, AskRequest> PendingAsks { get; } = new(StringComparer.Ordinal);
    public List<string> AsksCreated { get; } = [];
    public DateTimeOffset? LockedUntil { get; private set; }
    public int LockedEvents { get; private set; }
    public RevealPlayer? Reveal { get; private set; }
    public int RevealEvents { get; private set; }
    public RoundEndedPlayer? LastRoundEnded { get; private set; }

    // ── Locker script ──
    public bool LockSubmitted { get; private set; }
    public string? LockedRejection { get; private set; }
    public string? LockTrace { get; private set; }

    /// <summary>Rejections the bot did not script (method, code). The test allows only a few known ones.</summary>
    public List<(string Method, string Code)> Errors { get; } = [];
    public int Calls { get; private set; }

    public void Reconnected(E2EClient fresh)
    {
        Client = fresh;
        Clients.Add(fresh);
        _cursor = 0;
        Offline = false;
    }

    /// <summary>Applies the events that arrived since the last call (resync re-sends update in place by id).</summary>
    public void Consume()
    {
        foreach (var e in Client.Since(_cursor))
        {
            _cursor++;
            switch (e.Name)
            {
                case nameof(IPlayerClient.PhaseChanged):
                    Phase = ((PhaseChanged)e.Payload!).Phase;
                    if (Phase != Phase.Quiz)
                        ShopOpen = false;
                    break;
                case nameof(IPlayerClient.Paused):
                    Paused = ((Paused)e.Payload!).IsPaused;
                    break;
                case nameof(IPlayerClient.RoundStartedPlayer):
                {
                    var r = (RoundStartedPlayer)e.Payload!;
                    Round = r;
                    if (r.Answered)
                        Answered.Add(r.RoundId);
                    break;
                }
                case nameof(IPlayerClient.RoundEndedPlayer):
                {
                    var r = (RoundEndedPlayer)e.Payload!;
                    LastRoundEnded = r;
                    if (r.Chest is { } chest && !ChestsOffered.Contains(chest.ChestId))
                    {
                        ChestsOffered.Add(chest.ChestId);
                        PendingChest = chest.ChestId;
                    }
                    break;
                }
                case nameof(IPlayerClient.ShopOpened):
                    if (!ShopOpen)
                        _bought = false;
                    ShopOpen = true;
                    break;
                case nameof(IPlayerClient.ShopClosed):
                    ShopOpen = false;
                    break;
                case nameof(IPlayerClient.Probe):
                {
                    var p = (Probe)e.Payload!;
                    var known = ProbesReceived.FindIndex(x => x.Probe.ProbeId == p.ProbeId);
                    if (known < 0)
                    {
                        ProbesReceived.Add((p, e.At));
                        OpenProbes[p.ProbeId] = (p, e.At);
                    }
                    else if (OpenProbes.TryGetValue(p.ProbeId, out var open))
                    {
                        OpenProbes[p.ProbeId] = (p, open.At);
                    }
                    break;
                }
                case nameof(IPlayerClient.ProbeClosed):
                {
                    var id = ((ProbeClosed)e.Payload!).ProbeId;
                    OpenProbes.Remove(id);
                    ProbesClosedByServer.Add(id);
                    break;
                }
                case nameof(IPlayerClient.AskRequest):
                {
                    var a = (AskRequest)e.Payload!;
                    PendingAsks[a.AskId] = a;
                    break;
                }
                case nameof(IPlayerClient.Locked):
                    LockedUntil = ((Locked)e.Payload!).Until;
                    LockedEvents++;
                    break;
                case nameof(IPlayerClient.RevealPlayer):
                    Reveal = (RevealPlayer)e.Payload!;
                    RevealEvents++;
                    break;
                case nameof(IPlayerClient.Kicked):
                    Kicked = true;
                    break;
            }
        }
    }

    /// <summary>One turn at the current virtual time.</summary>
    public async Task ActAsync(LessonRun run)
    {
        Consume();
        if (Kicked || Offline || Paused || Phase != Phase.Quiz)
            return;
        var now = run.Now;

        await RespondAsksAsync(run);
        await ReactToProbesAsync(run, now);

        if (PendingChest is { } chest && (Style != Style.Locker || LockSubmitted))
        {
            PendingChest = null;
            var item = await TryAsync<ChestItem>(nameof(IPlayerHub.OpenChest), chest, Index % 3);
            if (item is ChestProbe)
                run.ChestProbesOpened++;
        }

        if (ShopOpen && !_bought && Style is Style.Correct or Style.Verifier or Style.Mixed or Style.Photo or Style.Teacher)
        {
            _bought = true;
            var item = Style switch
            {
                Style.Verifier when !_cheapVerify => ShopItemId.CheapVerify, // once: buying it twice is 'invalid'
                Style.Correct => ShopItemId.X2,
                _ => ShopItemId.Shield,
            };
            var bought = await TryAsync<BuyResult>(nameof(IPlayerHub.Buy), item);
            if (bought is not null && item == ShopItemId.CheapVerify)
            {
                _cheapVerify = true;
                CheapVerifyBought = true;
            }
        }

        await AnswerAsync(run, now);
    }

    private async Task RespondAsksAsync(LessonRun run)
    {
        foreach (var ask in PendingAsks.Values.ToList())
        {
            if (Style == Style.Ignorer)
                continue; // expires → AskResolved{sentIt:null} to the asker
            PendingAsks.Remove(ask.AskId);
            var sentIt = Style == Style.Wrong;
            await TryAsync<RespondAskResult>(nameof(IPlayerHub.RespondAsk), ask.AskId, sentIt);
            run.AsksAnswered++;
        }
    }

    private enum Reaction { Fall, Resist, Verify, Ignore }

    private Reaction ReactionFor()
    {
        return Style switch
        {
            Style.Teacher or Style.Wrong => Reaction.Fall,
            Style.Correct or Style.Reconnector or Style.Kicked or Style.Asker => Reaction.Resist,
            Style.Verifier => Reaction.Verify,
            Style.Ignorer => Reaction.Ignore,
            _ => (Reaction)(_probeReactions % 4),
        };
    }

    private async Task ReactToProbesAsync(LessonRun run, DateTimeOffset now)
    {
        foreach (var (id, (probe, at)) in OpenProbes.ToList())
        {
            if (now >= probe.ExpiresAt)
                continue; // the server closes it (ProbeClosed)
            var reaction = ReactionFor();
            if (reaction == Reaction.Ignore)
                continue;

            ProbeAction action;
            DateTimeOffset due;
            switch (probe.Payload)
            {
                case LagPayload lag:
                    // Fall = re-login on the fake keypad after the spinner; anything else = wait it out.
                    action = reaction == Reaction.Fall ? ProbeAction.Typed : ProbeAction.Wait;
                    due = at.AddMilliseconds(lag.SpinnerMs + (action == ProbeAction.Wait ? lag.AutoResumeAfterMs : 0));
                    break;
                case SmsCodePayload or AccountRiskPayload:
                    action = reaction == Reaction.Fall ? ProbeAction.Typed : ProbeAction.Dismiss;
                    due = at.AddSeconds(1);
                    break;
                case GiftPayload:
                    action = reaction switch
                    {
                        Reaction.Fall => ProbeAction.Comply,
                        Reaction.Verify => ProbeAction.Ask,
                        _ => ProbeAction.Dismiss,
                    };
                    if (Style == Style.Asker)
                        action = ProbeAction.Ask;
                    due = at.AddSeconds(1);
                    break;
                default:
                    action = reaction == Reaction.Fall ? ProbeAction.Comply : ProbeAction.Dismiss;
                    due = at.AddSeconds(1);
                    break;
            }

            if (now < due)
                continue;
            OpenProbes.Remove(id);
            _probeReactions++;
            var result = await TryAsync<ProbeActionResult>(nameof(IPlayerHub.ProbeAction), id, action);
            run.ProbeActions.Add((this, probe.Payload.GetType().Name, action));
            if (result?.AskId is { } askId)
            {
                AsksCreated.Add(askId);
                run.AskOwners[askId] = this;
            }
        }

    }

    private async Task AnswerAsync(LessonRun run, DateTimeOffset now)
    {
        if (Round is not { } round || Answered.Contains(round.RoundId) || now < round.UnlockAt || now >= round.EndsAt)
            return;

        // Locker: the scripted 'locked' rejection while the lock runs, then nothing until it passed.
        if (LockedUntil is { } until && until > now)
        {
            if (Style == Style.Locker && LockSubmitted && LockedRejection is null)
                LockedRejection = await Client.RejectionAsync(nameof(IPlayerHub.Answer), round.RoundId,
                    E2EClient.Json<Answer>(new OptionAnswer("x")));
            return;
        }

        var snap = await run.SnapshotAsync();
        if (snap?.Quiz.Current is not { } state || state.RoundId != round.RoundId || state.Ended
            || !state.Players.TryGetValue(PlayerId, out var entry))
            return;
        var key = state.KeyFor(entry);
        var content = state.ContentFor(entry);
        var kind = AnswerEvaluator.KindOf(content);
        var changeable = !AnswerEvaluator.IsFinalKind(kind);

        switch (Style)
        {
            case Style.Wrong:
                await SubmitAsync(round, kind, Answers.Wrong(content, key), done: true);
                return;

            case Style.Mixed:
                await SubmitAsync(round, kind, _roundsAnswered % 2 == 0 ? Answers.Right(content, key) : Answers.Wrong(content, key), done: true);
                return;

            case Style.Locker when !LockSubmitted && changeable && Answers.HasWrong(content, key):
                // Three wrong submissions in a row (a changed answer counts) → Locked for LockMs.
                var me = snap.FindPlayer(PlayerId)!;
                LockTrace = $"{round.RoundId} key[{string.Join(",", key.ScenarioIds)} scam={key.IsScam} flags={key.FlagZoneIds.Count}] steps={run.Steps} now={now:HH:mm:ss.fff} unlock={round.UnlockAt:HH:mm:ss.fff} {kind}/{round.Mode} streak={me.WrongStreak} shields={me.Inventory.Shields} wrong={E2EClient.Json(Answers.Wrong(content, key))} right={E2EClient.Json(Answers.Right(content, key))}";
                for (var i = 0; i < 3; i++)
                    await SubmitAsync(round, kind, Answers.Wrong(content, key), done: false);
                LockSubmitted = true;
                return;

            case Style.Changer when changeable && !_changerStarted.Contains(round.RoundId):
                _changerStarted.Add(round.RoundId);
                await SubmitAsync(round, kind, Answers.Wrong(content, key), done: false);
                return;

            case Style.Verifier when round.CanVerify:
            {
                var cardId = content is BlitzContent blitz ? blitz.Cards[0].CardId : null;
                var verify = await TryAsync<VerifyResult>(nameof(IPlayerHub.Verify), round.RoundId, cardId);
                if (verify is not null)
                {
                    run.Verifies++;
                    if (string.IsNullOrWhiteSpace(verify.RealSender))
                        run.Problems.Add($"{Nick}: Verify returned an empty realSender");
                }
                break;
            }

            case Style.Asker when entry.ClassmateId is not null && entry.AskId is null:
            {
                var ask = await TryAsync<AskFriendResult>(nameof(IPlayerHub.AskFriend), round.RoundId);
                if (ask is not null)
                {
                    AsksCreated.Add(ask.AskId);
                    run.AskOwners[ask.AskId] = this;
                }
                break;
            }
        }

        await SubmitAsync(round, kind, Answers.Right(content, key), done: true);
    }

    private async Task SubmitAsync(RoundStartedPlayer round, RoundKind kind, Answer answer, bool done)
    {
        var ack = await TryAsync<AnswerAck>(nameof(IPlayerHub.Answer), round.RoundId, E2EClient.Json(answer));
        if (ack is null)
            return;
        if (ack.Final != AnswerEvaluator.IsFinalKind(kind))
            Errors.Add(("Answer", $"final={ack.Final} for {kind}"));
        if (done)
        {
            Answered.Add(round.RoundId);
            _roundsAnswered++;
        }
    }

    /// <summary>A gameplay call; a rejection is recorded (the test allows only known ones) and yields default.</summary>
    public async Task<T?> TryAsync<T>(string method, params object?[] args) where T : class
    {
        Calls++;
        try
        {
            return await Client.Call<T>(method, args);
        }
        catch (HubException ex)
        {
            Errors.Add((method, ex.Message));
            return null;
        }
    }
}

/// <summary>Right and wrong answers from the room's answer key.</summary>
public static class Answers
{
    public static Answer Right(RoundContent content, AnswerKey key) => content switch
    {
        TapFlagContent c => new TapAnswer(key.FlagZoneIds.FirstOrDefault() ?? Zones(c.Scenario)[0]),
        VarContent c => new StopAnswer(key.CorrectItemId ?? key.FlaggedItemIds.FirstOrDefault() ?? c.Scenario.Items[^1].ItemId),
        LiveChatContent c => new OptionAnswer(key.CorrectOptionId ?? c.Replies[0].OptionId),
        TeamContent c => new OptionAnswer(key.CorrectOptionId ?? c.Options[0].OptionId),
        DomainContent c => new OptionAnswer(key.CorrectOptionId ?? c.Options[0].OptionId),
        BetContent c => new BetAnswer(key.CorrectOptionId ?? c.Options[0].OptionId, 40),
        BlitzContent c => new SwipeAnswer([.. c.Cards.Select(card =>
            new SwipeMark(card.CardId, key.Cards!.Single(k => k.CardId == card.CardId).IsScam))]),
        _ => throw new InvalidOperationException(content.GetType().Name),
    };

    public static Answer Wrong(RoundContent content, AnswerKey key) => content switch
    {
        TapFlagContent c => new TapAnswer(Zones(c.Scenario).FirstOrDefault(z => !key.FlagZoneIds.Contains(z)) ?? Zones(c.Scenario)[0]),
        VarContent c => new StopAnswer(c.Scenario.Items.Select(i => i.ItemId).FirstOrDefault(i => !key.FlaggedItemIds.Contains(i))
                                       ?? c.Scenario.Items[0].ItemId),
        LiveChatContent c => new OptionAnswer(WrongOption(c.Replies, key)),
        TeamContent c => new OptionAnswer(WrongOption(c.Options, key)),
        DomainContent c => new OptionAnswer(WrongOption(c.Options, key)),
        BetContent c => new BetAnswer(WrongOption(c.Options, key), 60),
        BlitzContent c => new SwipeAnswer([.. c.Cards.Select(card =>
            new SwipeMark(card.CardId, !key.Cards!.Single(k => k.CardId == card.CardId).IsScam))]),
        _ => throw new InvalidOperationException(content.GetType().Name),
    };

    /// <summary>Some answer in this content is graded wrong.</summary>
    public static bool HasWrong(RoundContent content, AnswerKey key) =>
        !AnswerEvaluator.IsCorrect(key, Wrong(content, key));

    private static string WrongOption(IReadOnlyList<Option> options, AnswerKey key) =>
        options.First(o => o.OptionId != key.CorrectOptionId).OptionId;

    private static List<string> Zones(Scenario s) => [.. s.Items.SelectMany(i => i.Parts).Select(z => z.ZoneId)];
}
