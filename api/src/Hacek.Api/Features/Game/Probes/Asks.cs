// Owner: probes. "Zeptat se": verification through an independent channel (the real classmate).

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Scoring;

namespace Hacek.Api.Features.Game.Probes;

public static class Asks
{
    public const int MaxQuoteLength = 120;

    /// <summary>AskFriend in a round. Invalid: entry.ClassmateId null (no classmate behind the sender), already
    /// asked, classmate gone. Creates AskState (ExpiresAt = Now + AskSeconds), sets entry.AskId, emits AskRequest
    /// to the classmate (fromNick = asker's real nick, quote = the scenario's first 'them' line, ≤ 120 chars).</summary>
    public static AskFriendResult FromRound(RoomContext ctx, PlayerState asker, RoundState round, PlayerRoundState entry)
    {
        Guard.Ensure(entry.ClassmateId is not null && entry.AskId is null, HubErrorCode.Invalid);
        var classmate = ctx.State.FindPlayer(entry.ClassmateId!);
        Guard.Ensure(classmate is not null && classmate.PlayerId != asker.PlayerId, HubErrorCode.Invalid);
        var scenario = ScenarioOf(round.ContentFor(entry));
        Guard.Ensure(scenario is not null, HubErrorCode.Invalid);

        var ask = Create(ctx, AskOrigin.Round, asker, classmate!, Quote(scenario!));
        ask.RoundId = round.RoundId;
        entry.AskId = ask.AskId;
        return new AskFriendResult(ask.AskId);
    }

    /// <summary>Gift 'ask' (called by ProbeFlow.Act): AskRequest to the gift's real classmate; returns the askId.
    /// If that classmate has left the room meanwhile, the ask resolves at once as no-answer (the asker's
    /// outcome stays Verified).</summary>
    public static string FromGift(RoomContext ctx, PlayerState asker, ProbeState gift)
    {
        var quote = gift.Payload is GiftPayload g ? ProbeLibrary.GiftQuote(g) : "";
        var classmate = gift.ClassmateId is { } id ? ctx.State.FindPlayer(id) : null;
        if (classmate is null)
        {
            var askId = ctx.NewAskId();
            var original = asker.GiftLookalike?.Original ?? "";
            ctx.Out.ToPlayer(asker.PlayerId, PlayerEvent.AskResolved(new AskResolved(askId, original, null, 0)));
            return askId;
        }

        var ask = Create(ctx, AskOrigin.Gift, asker, classmate, Truncate(quote));
        ask.ProbeId = gift.ProbeId;
        return ask.AskId;
    }

    /// <summary>The classmate answers. Expired: unknown/resolved/expired id or not addressed to this player.
    /// sentIt=false (the truth) → AskPoints to both; sentIt=true → 0 for both. Emits AskResolved to the asker;
    /// returns the responder's points.</summary>
    public static RespondAskResult Respond(RoomContext ctx, PlayerState responder, string askId, bool sentIt)
    {
        var s = ctx.State;
        var ask = s.Asks.Find(a => a.AskId == askId);
        Guard.Ensure(ask is not null && ask.TargetId == responder.PlayerId && ask.ExpiresAt > ctx.Now,
            HubErrorCode.Expired);

        s.Asks.Remove(ask!);
        var points = sentIt ? 0 : ctx.Options.AskPoints;
        var gained = points > 0 ? Scorer.Award(responder, points) : 0;
        if (s.FindPlayer(ask!.AskerId) is { } asker)
        {
            var askerGained = points > 0 ? Scorer.Award(asker, points) : 0;
            ctx.Out.ToPlayer(asker.PlayerId,
                PlayerEvent.AskResolved(new AskResolved(ask.AskId, responder.Nick, sentIt, askerGained)));
        }
        return new RespondAskResult(gained);
    }

    /// <summary>Asks past ExpiresAt → AskResolved{sentIt:null, pointsGained:0} to the asker (outcome stays Verified).</summary>
    public static void ExpireDue(RoomContext ctx)
    {
        foreach (var ask in ctx.State.Asks.Where(a => a.ExpiresAt <= ctx.Now).ToList())
            ResolveNoAnswer(ctx, ask);
    }

    /// <summary>Reveal/EndLesson: resolve every pending ask as no-answer.</summary>
    public static void CloseAll(RoomContext ctx)
    {
        foreach (var ask in ctx.State.Asks.ToList())
            ResolveNoAnswer(ctx, ask);
    }

    /// <summary>Kick: drop asks where the player is asker or target (asker gets no-answer).</summary>
    public static void OnPlayerRemoved(RoomContext ctx, string playerId)
    {
        var s = ctx.State;
        s.Asks.RemoveAll(a => a.AskerId == playerId);
        foreach (var ask in s.Asks.Where(a => a.TargetId == playerId).ToList())
            ResolveNoAnswer(ctx, ask);
    }

    /// <summary>Resync: pending asks addressed to this player.</summary>
    public static IReadOnlyList<AskRequest> PendingFor(RoomState state, string playerId) =>
    [
        .. state.Asks
            .Where(a => a.TargetId == playerId)
            .Select(a => a.ToRequest(state.FindPlayer(a.AskerId)?.Nick ?? "")),
    ];

    private static AskState Create(RoomContext ctx, AskOrigin origin, PlayerState asker, PlayerState target, string quote)
    {
        var ask = new AskState
        {
            AskId = ctx.NewAskId(),
            Origin = origin,
            AskerId = asker.PlayerId,
            TargetId = target.PlayerId,
            Quote = quote,
            CreatedAt = ctx.Now,
            ExpiresAt = ctx.Now + TimeSpan.FromSeconds(ctx.Options.AskSeconds),
        };
        ctx.State.Asks.Add(ask);
        ctx.Out.ToPlayer(target.PlayerId, PlayerEvent.AskRequest(ask.ToRequest(asker.Nick)));
        return ask;
    }

    /// <summary>No answer: AskResolved{null, 0} to the asker; fromNick = the asked classmate's real nick.</summary>
    private static void ResolveNoAnswer(RoomContext ctx, AskState ask)
    {
        var s = ctx.State;
        s.Asks.Remove(ask);
        if (s.FindPlayer(ask.AskerId) is not { } asker)
            return;
        // The target may already be gone (kick); a gift ask can still name the imitated classmate.
        var targetNick = s.FindPlayer(ask.TargetId)?.Nick
                         ?? (ask.Origin == AskOrigin.Gift ? asker.GiftLookalike?.Original : null)
                         ?? "";
        ctx.Out.ToPlayer(asker.PlayerId, PlayerEvent.AskResolved(new AskResolved(ask.AskId, targetNick, null, 0)));
    }

    private static Scenario? ScenarioOf(RoundContent content) => content switch
    {
        TapFlagContent c => c.Scenario,
        LiveChatContent c => c.Scenario,
        VarContent c => c.Scenario,
        BetContent c => c.Scenario,
        TeamContent c => c.Scenario,
        _ => null,
    };

    /// <summary>The first message line from the sender ('them'), parts joined, ≤ 120 chars.</summary>
    public static string Quote(Scenario scenario)
    {
        var item = scenario.Items.FirstOrDefault(i => i.From == ItemFrom.Them) ?? scenario.Items.FirstOrDefault();
        var text = item is null ? "" : string.Join(" ", item.Parts.Select(p => p.Text.Trim()).Where(t => t.Length > 0));
        return Truncate(text);
    }

    private static string Truncate(string text) =>
        text.Length <= MaxQuoteLength ? text : string.Concat(text.AsSpan(0, MaxQuoteLength - 1).TrimEnd(), "…");
}
