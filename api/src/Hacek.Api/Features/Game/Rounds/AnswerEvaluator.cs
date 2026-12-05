// Owner: rounds-scoring.

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Rounds;

/// <summary>Pure grading against an <see cref="AnswerKey"/>.</summary>
public static class AnswerEvaluator
{
    /// <summary>tapFlag: zone ∈ flags · var: item ∈ FlaggedItemIds · liveChat/domain/team: option = correct ·
    /// bet: option = correct · blitz: every card's fake mark = card.IsScam.</summary>
    public static bool IsCorrect(AnswerKey key, Answer answer)
    {
        ArgumentNullException.ThrowIfNull(key);
        return answer switch
        {
            TapAnswer t => key.FlagZoneIds.Contains(t.ZoneId),
            StopAnswer s => key.FlaggedItemIds.Contains(s.ItemId),
            OptionAnswer o => key.CorrectOptionId is not null && o.OptionId == key.CorrectOptionId,
            BetAnswer b => key.CorrectOptionId is not null && b.OptionId == key.CorrectOptionId,
            SwipeAnswer w => key.Cards is { Count: > 0 } && CardResults(key, w).Values.All(right => right),
            _ => false,
        };
    }

    /// <summary>Blitz: cardId → this player was right (a missing mark counts as wrong).</summary>
    public static IReadOnlyDictionary<string, bool> CardResults(AnswerKey key, SwipeAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(answer);
        var result = new Dictionary<string, bool>();
        foreach (var card in key.Cards ?? [])
        {
            var mark = answer.Marks?.FirstOrDefault(m => m?.CardId == card.CardId);
            result[card.CardId] = mark is not null && mark.Fake == card.IsScam;
        }

        return result;
    }

    /// <summary>True when the answer refers only to ids present in the content and matches the round kind.</summary>
    public static bool IsWellFormed(RoundKind kind, RoundContent content, Answer answer)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (answer is null || KindOf(content) != kind)
            return false;

        return (content, answer) switch
        {
            (TapFlagContent c, TapAnswer a) => ZoneIds(c.Scenario).Contains(a.ZoneId),
            (VarContent c, StopAnswer a) => c.Scenario.Items.Any(i => i.ItemId == a.ItemId),
            (LiveChatContent c, OptionAnswer a) => HasOption(c.Replies, a.OptionId),
            (TeamContent c, OptionAnswer a) => HasOption(c.Options, a.OptionId),
            (DomainContent c, OptionAnswer a) => HasOption(c.Options, a.OptionId),
            (BetContent c, BetAnswer a) => HasOption(c.Options, a.OptionId) && a.Percent is >= 0 and <= 100,
            (BlitzContent c, SwipeAnswer a) => MarksCoverCards(c, a),
            _ => false,
        };
    }

    /// <summary>
    /// Engine outcome of a closed entry for a scam key (null when the key has no trigger, is a blitz key — graded
    /// per card — or the player never answered → no update): wrong final → Fell (var: a wrong STOP after the first
    /// flagged item → Partial, "late, nothing complied", needs <paramref name="content"/>); a wrong submission then
    /// right final → Partial; verified (before the final answer) or asked, then right → Verified; right first time
    /// → Resisted.
    /// </summary>
    public static Outcome? QuizOutcome(AnswerKey key, PlayerRoundState entry, RoundContent? content = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(entry);
        if (!key.IsScam || key.Trigger is null || key.Cards is not null || entry.Submissions.Count == 0)
            return null;

        var last = entry.Submissions[^1];
        if (!last.Correct)
            return IsLateStop(key, last.Answer, content) ? Outcome.Partial : Outcome.Fell;
        if (entry.PriorWrong || entry.Submissions.Take(entry.Submissions.Count - 1).Any(s => !s.Correct))
            return Outcome.Partial;
        if (VerifiedBefore(entry, last.At) || entry.AskId is not null)
            return Outcome.Verified;
        return Outcome.Resisted;
    }

    /// <summary>Blitz: per scam card with a trigger, right → Resisted (Verified when that card was verified before
    /// the swipe), wrong → Fell. Empty when the player never swiped.</summary>
    public static IReadOnlyList<(Trigger Trigger, Outcome Outcome)> BlitzOutcomes(AnswerKey key, PlayerRoundState entry)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(entry);
        if (key.Cards is null || entry.Submissions.Count == 0 || entry.Submissions[^1].Answer is not SwipeAnswer swipe)
            return [];

        var results = CardResults(key, swipe);
        var list = new List<(Trigger, Outcome)>();
        foreach (var card in key.Cards)
        {
            if (!card.IsScam || card.Trigger is not { } trigger)
                continue;
            var right = results.TryGetValue(card.CardId, out var r) && r;
            var verified = entry.VerifiedCardIds.Contains(card.CardId);
            list.Add((trigger, right ? (verified ? Outcome.Verified : Outcome.Resisted) : Outcome.Fell));
        }

        return list;
    }

    /// <summary>The round kind a content is played as (its JSON discriminator).</summary>
    public static RoundKind KindOf(RoundContent content) => content switch
    {
        TapFlagContent => RoundKind.TapFlag,
        LiveChatContent => RoundKind.LiveChat,
        VarContent => RoundKind.Var,
        DomainContent => RoundKind.Domain,
        BlitzContent => RoundKind.Blitz,
        BetContent => RoundKind.Bet,
        TeamContent => RoundKind.Team,
        _ => throw new ArgumentOutOfRangeException(nameof(content)),
    };

    /// <summary>domain, bet and blitz answers are final at once; the others may change until endsAt.</summary>
    public static bool IsFinalKind(RoundKind kind) => kind is RoundKind.Domain or RoundKind.Bet or RoundKind.Blitz;

    /// <summary>Verify recorded no later than <paramref name="at"/> (a verify after the final answer earns nothing).</summary>
    public static bool VerifiedBefore(PlayerRoundState entry, DateTimeOffset at) =>
        entry.VerifiedAt is { } v && v <= at;

    private static bool IsLateStop(AnswerKey key, Answer answer, RoundContent? content)
    {
        if (answer is not StopAnswer stop || content is not VarContent v || key.CorrectItemId is null)
            return false;
        var items = v.Scenario.Items;
        var first = items.ToList().FindIndex(i => i.ItemId == key.CorrectItemId);
        var stopped = items.ToList().FindIndex(i => i.ItemId == stop.ItemId);
        return first >= 0 && stopped > first;
    }

    private static HashSet<string> ZoneIds(Scenario s) =>
        [.. s.Items.SelectMany(i => i.Parts).Select(z => z.ZoneId)];

    private static bool HasOption(IReadOnlyList<Option> options, string? id) =>
        id is not null && options.Any(o => o.OptionId == id);

    private static bool MarksCoverCards(BlitzContent content, SwipeAnswer answer)
    {
        if (answer.Marks is null || answer.Marks.Count != content.Cards.Count || answer.Marks.Any(m => m is null))
            return false;
        var cardIds = content.Cards.Select(c => c.CardId).ToHashSet();
        var marked = answer.Marks.Select(m => m.CardId).ToHashSet();
        return marked.Count == answer.Marks.Count && marked.SetEquals(cardIds);
    }
}
