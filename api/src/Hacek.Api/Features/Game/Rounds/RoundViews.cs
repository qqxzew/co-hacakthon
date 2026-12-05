// Owner: rounds-scoring. The single place that maps round state to contract events (live and resync).

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game.Rounds;

public static class RoundViews
{
    /// <summary>content only for common rounds; teams = member count per team (team rounds) else null.</summary>
    public static RoundStartedHost StartedHost(RoundState round)
    {
        ArgumentNullException.ThrowIfNull(round);
        return new RoundStartedHost(
            round.RoundId, round.Index, round.Total, round.Kind, round.Mode, [.. round.Modifiers],
            round.Mode == RoundMode.Common ? round.CommonContent : null,
            TeamSizes(round),
            round.SecretLabel, round.UnlockAt, round.EndsAt);
    }

    /// <summary>Personal or common content; card; team; canVerify (false for domain); verifyCostMs
    /// (CheapVerifyCostMs with cheapVerify); answered = the player already has a submission.
    /// kind = the kind this player's content is played as.</summary>
    public static RoundStartedPlayer StartedPlayer(RoundState round, PlayerState player, GameOptions options)
    {
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(options);
        var entry = Entry(round, player);
        var content = round.ContentFor(entry);
        var kind = AnswerEvaluator.KindOf(content);
        TeamColor? team = round.Teams is not null && round.Teams.TryGetValue(player.PlayerId, out var t) ? t : null;
        return new RoundStartedPlayer(
            round.RoundId, round.Index, round.Total, kind, round.Mode, [.. round.Modifiers],
            content, entry.Card, team, round.SecretLabel,
            CanVerify: kind != RoundKind.Domain,
            VerifyCostMs: player.Inventory.CheapVerify ? options.CheapVerifyCostMs : options.VerifyCostMs,
            Answered: entry.Submissions.Count > 0,
            round.UnlockAt, round.EndsAt);
    }

    /// <summary>Common: flags, correct ids, heatmap/stopCounts/optionCounts from final answers, teamScores,
    /// breakdown. Personal: flagZoneIds [] and every content field null (realtime.ts Semantics).</summary>
    public static RoundEndedHost EndedHost(RoundState round)
    {
        ArgumentNullException.ThrowIfNull(round);
        var answered = RoundFlow.AnsweredCount(round);
        if (round.Mode != RoundMode.Common || round.CommonKey is null || round.CommonContent is null)
            return new RoundEndedHost(round.RoundId, answered, round.Players.Count, [], null, null, null, null, null, null, null, null);

        var key = round.CommonKey;
        var kind = AnswerEvaluator.KindOf(round.CommonContent);
        var finals = round.Players.Values.Where(e => e.Submissions.Count > 0).Select(e => e.Submissions[^1].Answer).ToList();

        Dictionary<string, int>? heatmap = null, stops = null, options = null;
        switch (kind)
        {
            case RoundKind.TapFlag:
                heatmap = Count(finals.OfType<TapAnswer>().Select(a => a.ZoneId));
                break;
            case RoundKind.Var:
                stops = Count(finals.OfType<StopAnswer>().Select(a => a.ItemId));
                break;
            case RoundKind.LiveChat or RoundKind.Team:
                options = Count(finals.OfType<OptionAnswer>().Select(a => a.OptionId));
                break;
            case RoundKind.Bet:
                options = Count(finals.OfType<BetAnswer>().Select(a => a.OptionId));
                break;
        }

        return new RoundEndedHost(
            round.RoundId, answered, round.Players.Count,
            [.. key.FlagZoneIds],
            CorrectOption(kind, key),
            kind == RoundKind.Var ? key.CorrectItemId : null,
            FakeCards(key),
            heatmap, stops, options,
            TeamScores(round),
            key.Breakdown);
    }

    /// <summary>The player's own result, key fields, points, total, rank, chest offer (if unopened).</summary>
    public static RoundEndedPlayer EndedPlayer(RoundState round, PlayerState player, RoomState state)
    {
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(state);
        var entry = Entry(round, player);
        var key = round.KeyFor(entry);
        var kind = AnswerEvaluator.KindOf(round.ContentFor(entry));
        var chest = entry.ChestId is { } id && state.Chests.Exists(c => c.ChestId == id && c.PlayerId == player.PlayerId)
            ? new ChestOffer(id)
            : null;
        return new RoundEndedPlayer(
            round.RoundId,
            entry.Result ?? RoundResult.Timeout,
            [.. key.FlagZoneIds],
            CorrectOption(kind, key),
            kind == RoundKind.Var ? key.CorrectItemId : null,
            FakeCards(key),
            entry.CardResults is null ? null : new Dictionary<string, bool>(entry.CardResults),
            TeamScores(round),
            entry.PointsGained,
            player.Score,
            player.Rank,
            chest);
    }

    private static PlayerRoundState Entry(RoundState round, PlayerState player) =>
        round.Players.TryGetValue(player.PlayerId, out var entry)
            ? entry
            : throw new InvalidOperationException("The player is not a participant of this round.");

    private static string? CorrectOption(RoundKind kind, AnswerKey key) =>
        kind is RoundKind.LiveChat or RoundKind.Domain or RoundKind.Bet or RoundKind.Team ? key.CorrectOptionId : null;

    private static List<string>? FakeCards(AnswerKey key) =>
        key.Cards is null ? null : [.. key.Cards.Where(c => c.IsScam).Select(c => c.CardId)];

    private static Dictionary<TeamColor, int>? TeamScores(RoundState round) =>
        round.TeamScores is null ? null : new Dictionary<TeamColor, int>(round.TeamScores);

    private static Dictionary<TeamColor, int>? TeamSizes(RoundState round) =>
        round.Teams is null
            ? null
            : round.Teams.Values.GroupBy(c => c).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());

    private static Dictionary<string, int> Count(IEnumerable<string> ids)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in ids)
            counts[id] = counts.GetValueOrDefault(id) + 1;
        return counts;
    }
}
