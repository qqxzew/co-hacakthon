using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Api.Features.Game.Scoring;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Contract;

namespace Hacek.Api.Tests.Game.Rounds;

public class RoundViewsTests
{
    private static JsonObject Json<T>(T value) => JsonSerializer.SerializeToNode(value, HacekJson.Options)!.AsObject();

    private static void SameKeys(string fixture, JsonObject actual)
    {
        var expected = Fixtures.Load(fixture).AsObject();
        Assert.Equal(expected.Select(p => p.Key).Order(StringComparer.Ordinal), actual.Select(p => p.Key).Order(StringComparer.Ordinal));
    }

    private static void RoundTrips<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, HacekJson.Options);
        var back = JsonSerializer.Deserialize<T>(json, HacekJson.Options);
        Assert.Equal(json, JsonSerializer.Serialize(back, HacekJson.Options));
    }

    [Fact]
    public void Personal_round_hides_content_from_the_host()
    {
        var h = new RoundHarness(4);
        var round = h.Start(RoundKind.TapFlag, RoundMode.Personal, 3);
        h.Answer(1, h.RightTap(1));
        h.Answer(2, h.WrongTap(2));
        h.Close();

        var started = Json(RoundViews.StartedHost(round));
        SameKeys("round-started-host-personal.json", started);
        Assert.Null(started["content"]);
        Assert.Null(started["teams"]);

        var ended = Json(RoundViews.EndedHost(round, h.State));
        var expected = Fixtures.Load("round-ended-host-personal.json").AsObject();
        expected["roundId"] = round.RoundId;
        expected["answered"] = 2;
        expected["players"] = 4;
        Assert.True(JsonNode.DeepEquals(expected, ended), ended.ToJsonString());
    }

    [Fact]
    public void Common_tapFlag_heatmap_counts_final_taps()
    {
        var h = new RoundHarness(4);
        var round = h.Start(RoundKind.TapFlag, RoundMode.Common);
        var right = h.RightTap(1);
        var wrong = h.WrongTap(1);
        h.Answer(1, wrong, 10);
        h.Answer(1, right, 20);       // changed: only the last tap counts
        h.Answer(2, right, 30);
        h.Answer(3, wrong, 40);
        h.Close();

        var view = RoundViews.EndedHost(round, h.State);
        Assert.Equal(new Dictionary<string, int> { [right.ZoneId] = 2, [wrong.ZoneId] = 1 }, view.Heatmap);
        Assert.Equal(3, view.Answered);
        Assert.Equal(4, view.Players);
        Assert.Equal(round.CommonKey!.FlagZoneIds, view.FlagZoneIds);
        Assert.Equal(round.CommonKey.Breakdown, view.Breakdown);
        Assert.Null(view.StopCounts);
        Assert.Null(view.OptionCounts);
        Assert.Null(view.CorrectOptionId);
        Assert.Null(view.CorrectItemId);
        Assert.Null(view.FakeCardIds);
        Assert.Null(view.TeamScores);
        SameKeys("round-ended-host.json", Json(view));
        RoundTrips(view);
    }

    [Fact]
    public void Common_var_reports_stop_counts_and_the_stop_item()
    {
        var h = new RoundHarness(3);
        var round = h.Start(RoundKind.Var, RoundMode.Common);
        var items = h.ScenarioOf(1).Items;
        h.Answer(1, new StopAnswer(items[1].ItemId));
        h.Answer(2, new StopAnswer(items[1].ItemId));
        h.Answer(3, new StopAnswer(items[3].ItemId));
        h.Close();

        var view = RoundViews.EndedHost(round, h.State);
        Assert.Equal(new Dictionary<string, int> { [items[1].ItemId] = 2, [items[3].ItemId] = 1 }, view.StopCounts);
        Assert.Equal(items[1].ItemId, view.CorrectItemId);
        Assert.Null(view.Heatmap);
        SameKeys("round-ended-host-var.json", Json(view));

        var player = RoundViews.EndedPlayer(round, h.P(3), h.State);
        Assert.Equal(RoundResult.Correct, player.Result);      // any flagged item is accepted
        Assert.Equal(items[1].ItemId, player.CorrectItemId);
        SameKeys("round-ended-player-var.json", Json(player));
    }

    [Fact]
    public void Option_rounds_report_option_counts_and_the_correct_option()
    {
        var h = new RoundHarness(3);
        var round = h.Start(RoundKind.LiveChat, RoundMode.Common, 4);
        h.Answer(1, h.RightOption(1));
        h.Answer(2, h.WrongOption(2));
        h.Close();
        var view = RoundViews.EndedHost(round, h.State);
        Assert.Equal(round.CommonKey!.CorrectOptionId, view.CorrectOptionId);
        Assert.Equal(2, view.OptionCounts!.Values.Sum());
        Assert.Equal(1, view.OptionCounts[round.CommonKey.CorrectOptionId!]);
    }

    [Fact]
    public void Blitz_views_list_fake_cards_and_card_results()
    {
        var h = new RoundHarness(2);
        var round = h.Start(RoundKind.Blitz, RoundMode.Common);
        h.Answer(1, h.Swipe(1, wrongCards: 1));
        h.Close();

        var host = RoundViews.EndedHost(round, h.State);
        Assert.Equal(round.CommonKey!.Cards!.Where(c => c.IsScam).Select(c => c.CardId), host.FakeCardIds);
        SameKeys("round-ended-host-blitz.json", Json(host));

        var player = RoundViews.EndedPlayer(round, h.P(1), h.State);
        Assert.Equal(RoundResult.Wrong, player.Result);
        Assert.Equal(3, player.CardResults!.Count);
        Assert.Equal(2, player.CardResults.Values.Count(v => v));
        SameKeys("round-ended-player-blitz.json", Json(player));
        RoundTrips(player);

        var started = Json(RoundViews.StartedPlayer(round, h.P(2), h.Options));
        SameKeys("round-started-player-blitz.json", started);
        Assert.Equal("blitz", started["content"]!["kind"]!.GetValue<string>());
    }

    [Fact]
    public void Blitz_counts_final_swipes_per_card_from_ten_players()
    {
        var h = new RoundHarness(11);
        var round = h.Start(RoundKind.Blitz, RoundMode.Common);
        for (var p = 1; p <= 6; p++)
            h.Answer(p, h.Swipe(p));                 // all right
        for (var p = 7; p <= 9; p++)
            h.Answer(p, h.Swipe(p, wrongCards: 1));  // first card flipped
        h.Answer(10, h.Swipe(10, wrongCards: 3));    // every card flipped; player 11 never swipes
        h.Close();

        var view = RoundViews.EndedHost(round, h.State);
        Assert.True(view.BlitzCounts.IsPresent);
        var counts = view.BlitzCounts.Value!;
        var cards = round.CommonKey!.Cards!;
        Assert.Equal(cards.Select(c => c.CardId).Order(StringComparer.Ordinal), counts.Keys.Order(StringComparer.Ordinal));
        for (var i = 0; i < cards.Count; i++)
        {
            var flipped = (i == 0 ? 3 : 0) + 1;
            var asScam = cards[i].IsScam ? 10 - flipped : flipped;
            Assert.Equal(new BlitzCount(asScam, 10 - asScam), counts[cards[i].CardId]);
        }

        var json = Json(view);
        SameKeys("round-ended-host-blitz.json", json);
        Assert.Equal(10, json["blitzCounts"]![cards[0].CardId]!["fake"]!.GetValue<int>() + json["blitzCounts"]![cards[0].CardId]!["real"]!.GetValue<int>());
        RoundTrips(view);
    }

    [Fact]
    public void Blitz_counts_are_null_below_ten_players_and_in_personal_rounds()
    {
        var small = new RoundHarness(9);
        var round = small.Start(RoundKind.Blitz, RoundMode.Common);
        for (var p = 1; p <= 9; p++)
            small.Answer(p, small.Swipe(p));
        small.Close();
        var view = RoundViews.EndedHost(round, small.State);
        Assert.Equal(Omittable.Null<IReadOnlyDictionary<string, BlitzCount>>(), view.BlitzCounts);
        var json = Json(view);
        Assert.True(json.ContainsKey("blitzCounts"));
        Assert.Null(json["blitzCounts"]);
        SameKeys("round-ended-host-blitz-small.json", json);
        RoundTrips(view);

        var personal = new RoundHarness(12);
        var personalRound = personal.Start(RoundKind.Blitz, RoundMode.Personal);
        personal.Close();
        json = Json(RoundViews.EndedHost(personalRound, personal.State));
        Assert.True(json.ContainsKey("blitzCounts"));
        Assert.Null(json["blitzCounts"]);
    }

    [Fact]
    public void Blitz_counts_do_not_count_the_teacher_toward_ten()
    {
        // 9 students + the teacher = 10 round participants, but only 9 students: no class numbers (rule 7).
        var h = new RoundHarness(10, teacher: true);
        var round = h.Start(RoundKind.Blitz, RoundMode.Common);
        Assert.Equal(10, round.Players.Count);
        for (var p = 1; p <= 10; p++)
            h.Answer(p, h.Swipe(p));
        h.Close();
        Assert.Equal(Omittable.Null<IReadOnlyDictionary<string, BlitzCount>>(), RoundViews.EndedHost(round, h.State).BlitzCounts);
    }

    [Fact]
    public void Blitz_counts_skip_the_teachers_swipe()
    {
        // 10 students + the teacher: numbers shown, built from the 10 students' swipes only.
        var h = new RoundHarness(11, teacher: true);
        var round = h.Start(RoundKind.Blitz, RoundMode.Common);
        for (var p = 1; p <= 10; p++)
            h.Answer(p, h.Swipe(p));
        h.Answer(11, h.Swipe(11, wrongCards: 3));   // the teacher flips every card
        h.Close();

        var counts = RoundViews.EndedHost(round, h.State).BlitzCounts.Value!;
        foreach (var card in round.CommonKey!.Cards!)
            Assert.Equal(card.IsScam ? new BlitzCount(10, 0) : new BlitzCount(0, 10), counts[card.CardId]);
    }

    [Theory]
    [InlineData(RoundKind.TapFlag, RoundMode.Common)]
    [InlineData(RoundKind.Var, RoundMode.Common)]
    [InlineData(RoundKind.LiveChat, RoundMode.Common)]
    [InlineData(RoundKind.TapFlag, RoundMode.Personal)]
    public void Blitz_counts_are_omitted_on_other_kinds(RoundKind kind, RoundMode mode)
    {
        var h = new RoundHarness(12);
        var round = h.Start(kind, mode);
        h.Close();

        var view = RoundViews.EndedHost(round, h.State);
        Assert.False(view.BlitzCounts.IsPresent);
        var json = Json(view);
        Assert.False(json.ContainsKey("blitzCounts"));
        RoundTrips(view);
    }

    [Fact]
    public void Blitz_counts_key_reads_as_omitted_null_or_value()
    {
        var omitted = JsonSerializer.Deserialize<RoundEndedHost>(
            Fixtures.Load("round-ended-host.json").ToJsonString(), HacekJson.Options)!;
        Assert.Equal(default, omitted.BlitzCounts);

        var nulled = JsonSerializer.Deserialize<RoundEndedHost>(
            Fixtures.Load("round-ended-host-blitz-small.json").ToJsonString(), HacekJson.Options)!;
        Assert.Equal(Omittable.Null<IReadOnlyDictionary<string, BlitzCount>>(), nulled.BlitzCounts);

        var full = JsonSerializer.Deserialize<RoundEndedHost>(
            Fixtures.Load("round-ended-host-blitz.json").ToJsonString(), HacekJson.Options)!;
        Assert.Equal(new BlitzCount(18, 6), full.BlitzCounts.Value!["c1"]);
    }

    [Fact]
    public void Ended_player_shows_points_rank_and_an_unopened_chest()
    {
        var h = new RoundHarness(2);
        h.P(1).ChestProbeWanted = true;
        var round = h.Start(RoundKind.TapFlag, RoundMode.Common);
        h.Answer(1, h.RightTap(1));
        h.Close();

        var view = RoundViews.EndedPlayer(round, h.P(1), h.State);
        Assert.Equal(1300, view.PointsGained);
        Assert.Equal(1300, view.Total);
        Assert.Equal(1, view.Rank);
        Assert.NotNull(view.Chest);
        SameKeys("round-ended-player.json", Json(view));

        Chests.Open(h.Ctx(round.EndsAt), h.P(1), view.Chest!.ChestId, 0);
        Assert.Null(RoundViews.EndedPlayer(round, h.P(1), h.State).Chest);

        var timeout = RoundViews.EndedPlayer(round, h.P(2), h.State);
        Assert.Equal(RoundResult.Timeout, timeout.Result);
        Assert.Equal(0, timeout.PointsGained);
        Assert.Equal(2, timeout.Rank);
        SameKeys("round-ended-player-timeout.json", Json(timeout));
    }

    [Fact]
    public void Started_player_matches_the_fixture_shape_and_marks_answered()
    {
        var h = new RoundHarness(2);
        var round = h.Start(RoundKind.TapFlag, RoundMode.Personal, 3);
        var before = RoundViews.StartedPlayer(round, h.P(1), h.Options);
        Assert.False(before.Answered);
        Assert.True(before.CanVerify);
        Assert.Equal(3000, before.VerifyCostMs);
        Assert.Equal(RoundMode.Personal, before.Mode);
        SameKeys("round-started-player.json", Json(before));
        RoundTrips(before);

        h.Answer(1, h.RightTap(1));
        Assert.True(RoundViews.StartedPlayer(round, h.P(1), h.Options).Answered);
    }

    [Fact]
    public void Domain_and_bet_and_team_views_match_their_fixtures()
    {
        var d = new RoundHarness(1, RoundTestContent.Seed());
        var domain = d.Start(RoundKind.Domain, RoundMode.Personal, 2);
        SameKeys("round-started-player-domain.json", Json(RoundViews.StartedPlayer(domain, d.P(1), d.Options)));

        var b = new RoundHarness(1);
        var bet = b.Start(RoundKind.Bet, RoundMode.Personal, 2);
        SameKeys("round-started-player-bet.json", Json(RoundViews.StartedPlayer(bet, b.P(1), b.Options)));

        var t = new RoundHarness(4);
        var team = t.Start(RoundKind.Team, RoundMode.Common, 4);
        SameKeys("round-started-host-team.json", Json(RoundViews.StartedHost(team)));
        SameKeys("round-started-player-team.json", Json(RoundViews.StartedPlayer(team, t.P(1), t.Options)));
        t.Answer(1, t.RightOption(1));
        t.Close();
        var ended = RoundViews.EndedPlayer(team, t.P(1), t.State);
        Assert.NotNull(ended.TeamScores);
        SameKeys("round-ended-player-team.json", Json(ended));

        var lb = Json(Scorer.Leaderboard(t.State));
        SameKeys("leaderboard-teams.json", lb);
        Assert.NotNull(lb["entries"]![0]!["team"]);
    }

    [Fact]
    public void Common_started_host_carries_content_and_fixture_keys()
    {
        var h = new RoundHarness(2);
        var round = h.Start(RoundKind.Var, RoundMode.Common, 4);
        var json = Json(RoundViews.StartedHost(round));
        SameKeys("round-started-host-common.json", json);
        Assert.Equal("var", json["content"]!["kind"]!.GetValue<string>());
        RoundTrips(RoundViews.StartedHost(round));
    }

    [Fact]
    public void Leaderboard_matches_the_fixture_shape()
    {
        var h = new RoundHarness(3);
        h.P(2).Score = 500;
        Scorer.Rerank(h.Ctx());
        var json = Json(Scorer.Leaderboard(h.State));
        SameKeys("leaderboard.json", json);
        var entry = json["entries"]![0]!.AsObject();
        var fixtureEntry = Fixtures.Load("leaderboard.json")["entries"]![0]!.AsObject();
        Assert.Equal(fixtureEntry.Select(p => p.Key).Order(), entry.Select(p => p.Key).Order());
    }
}
