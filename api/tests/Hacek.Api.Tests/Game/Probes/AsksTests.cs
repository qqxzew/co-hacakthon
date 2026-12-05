using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class AsksTests
{
    private static readonly DateTimeOffset T0 = ProbeTestKit.QuizStart.AddMinutes(3);

    private readonly RecordingRoomOutput _out = new();

    private RoomContext At(RoomState state, DateTimeOffset now) => ProbeTestKit.Ctx(state, now, ProbeTestKit.Engine(), _out);

    private static HubErrorCode Code(Action a) => Assert.Throws<GameException>(a).Code;

    private static Scenario FriendScenario(string firstLine) => new(
        "s-friend", World.Social, ScenarioChannel.Chat, new ScenarioSender("Mlzný Sumec", LooksLikeClassmate: true),
        [
            new ScenarioItem("i0", ItemFrom.System, [new Zone("z0", "Dnes 9:12")]),
            new ScenarioItem("i1", ItemFrom.Them, [new Zone("z1", firstLine), new Zone("z2", "pls rychle 🙏")]),
            new ScenarioItem("i2", ItemFrom.Them, [new Zone("z3", "druhý řádek")]),
        ]);

    private static (RoomState State, RoundState Round, PlayerRoundState Entry) RoundSetup(string firstLine = "ahoj, pošli mi kód co ti přišel")
    {
        var state = ProbeTestKit.QuizState(4);
        var entry = new PlayerRoundState { Content = new TapFlagContent(FriendScenario(firstLine)), ClassmateId = "p2" };
        var round = new RoundState { RoundId = "r3", Players = { ["p1"] = entry } };
        state.Quiz.Current = round;
        return (state, round, entry);
    }

    [Fact]
    public void AskFriend_sends_the_real_classmate_a_request_with_the_askers_real_nick()
    {
        var (state, round, entry) = RoundSetup();
        var asker = state.Players[0];

        var result = Asks.FromRound(At(state, T0), asker, round, entry);

        Assert.Equal("a1", result.AskId);
        Assert.Equal(result.AskId, entry.AskId);
        var ask = Assert.Single(state.Asks);
        Assert.Equal((AskOrigin.Round, "p1", "p2", "r3", T0.AddSeconds(15)), (ask.Origin, ask.AskerId, ask.TargetId, ask.RoundId, ask.ExpiresAt));
        var sent = Assert.Single(_out.Log);
        Assert.Equal(("AskRequest", "p2"), (sent.Name, sent.Key));
        Assert.Equal(new AskRequest("a1", asker.Nick, "ahoj, pošli mi kód co ti přišel pls rychle 🙏", T0.AddSeconds(15)), sent.Payload);
    }

    [Fact]
    public void Quote_is_capped_at_120_chars()
    {
        var (state, round, entry) = RoundSetup(new string('x', 300));
        Asks.FromRound(At(state, T0), state.Players[0], round, entry);
        var quote = Assert.Single(state.Asks).Quote;
        Assert.True(quote.Length <= 120);
        Assert.EndsWith("…", quote, StringComparison.Ordinal);
    }

    [Fact]
    public void AskFriend_invalid_without_classmate_twice_or_classmate_gone()
    {
        var (state, round, entry) = RoundSetup();
        var asker = state.Players[0];

        entry.ClassmateId = null;
        Assert.Equal(HubErrorCode.Invalid, Code(() => Asks.FromRound(At(state, T0), asker, round, entry)));

        entry.ClassmateId = "p9";
        Assert.Equal(HubErrorCode.Invalid, Code(() => Asks.FromRound(At(state, T0), asker, round, entry)));

        entry.ClassmateId = "p2";
        Asks.FromRound(At(state, T0), asker, round, entry);
        Assert.Equal(HubErrorCode.Invalid, Code(() => Asks.FromRound(At(state, T0), asker, round, entry)));
        Assert.Single(state.Asks);
    }

    [Fact]
    public void Truthful_answer_gives_points_to_both()
    {
        var (state, round, entry) = RoundSetup();
        var asker = state.Players[0];
        var friend = state.Players[1];
        var askId = Asks.FromRound(At(state, T0), asker, round, entry).AskId;
        _out.Clear();

        var result = Asks.Respond(At(state, T0.AddSeconds(5)), friend, askId, sentIt: false);

        Assert.Equal(150, result.PointsGained);
        Assert.Equal(150, friend.Score);
        Assert.Equal(150, asker.Score);
        Assert.Empty(state.Asks);
        var sent = Assert.Single(_out.Log);
        Assert.Equal(("AskResolved", "p1"), (sent.Name, sent.Key));
        Assert.Equal(new AskResolved(askId, friend.Nick, false, 150), sent.Payload);
    }

    [Fact]
    public void Claiming_to_have_sent_it_gives_nothing()
    {
        var (state, round, entry) = RoundSetup();
        var askId = Asks.FromRound(At(state, T0), state.Players[0], round, entry).AskId;
        _out.Clear();
        var result = Asks.Respond(At(state, T0.AddSeconds(5)), state.Players[1], askId, sentIt: true);
        Assert.Equal(0, result.PointsGained);
        Assert.Equal(0, state.Players[0].Score);
        Assert.Equal(new AskResolved(askId, state.Players[1].Nick, true, 0), Assert.Single(_out.Log).Payload);
    }

    [Fact]
    public void Respond_expired_for_unknown_wrong_responder_late_or_resolved()
    {
        var (state, round, entry) = RoundSetup();
        var askId = Asks.FromRound(At(state, T0), state.Players[0], round, entry).AskId;

        Assert.Equal(HubErrorCode.Expired, Code(() => Asks.Respond(At(state, T0), state.Players[1], "a99", false)));
        Assert.Equal(HubErrorCode.Expired, Code(() => Asks.Respond(At(state, T0), state.Players[2], askId, false)));
        Assert.Equal(HubErrorCode.Expired, Code(() => Asks.Respond(At(state, T0.AddSeconds(15)), state.Players[1], askId, false)));
        Assert.Single(state.Asks);

        Asks.Respond(At(state, T0.AddSeconds(1)), state.Players[1], askId, false);
        Assert.Equal(HubErrorCode.Expired, Code(() => Asks.Respond(At(state, T0.AddSeconds(2)), state.Players[1], askId, false)));
    }

    [Fact]
    public void Expiry_resolves_as_no_answer()
    {
        var (state, round, entry) = RoundSetup();
        var askId = Asks.FromRound(At(state, T0), state.Players[0], round, entry).AskId;
        _out.Clear();

        Asks.ExpireDue(At(state, T0.AddSeconds(14)));
        Assert.Single(state.Asks);

        Asks.ExpireDue(At(state, T0.AddSeconds(15)));
        Assert.Empty(state.Asks);
        Assert.Equal(new AskResolved(askId, state.Players[1].Nick, null, 0), Assert.Single(_out.Log).Payload);
    }

    [Fact]
    public void CloseAll_resolves_every_pending_ask()
    {
        var (state, round, entry) = RoundSetup();
        Asks.FromRound(At(state, T0), state.Players[0], round, entry);
        _out.Clear();
        Asks.CloseAll(At(state, T0.AddSeconds(2)));
        Assert.Empty(state.Asks);
        var resolved = Assert.IsType<AskResolved>(Assert.Single(_out.Log).Payload);
        Assert.Null(resolved.SentIt);
    }

    [Fact]
    public void Removing_the_target_resolves_and_removing_the_asker_drops()
    {
        var (state, round, entry) = RoundSetup();
        Asks.FromRound(At(state, T0), state.Players[0], round, entry);
        _out.Clear();
        Asks.OnPlayerRemoved(At(state, T0.AddSeconds(1)), "p2");
        Assert.Empty(state.Asks);
        Assert.Equal(("AskResolved", "p1"), (_out.Log.Single().Name, _out.Log.Single().Key));

        var (state2, round2, entry2) = RoundSetup();
        Asks.FromRound(At(state2, T0), state2.Players[0], round2, entry2);
        _out.Clear();
        Asks.OnPlayerRemoved(At(state2, T0.AddSeconds(1)), "p1");
        Assert.Empty(state2.Asks);
        Assert.Empty(_out.Log);
    }

    [Fact]
    public void PendingFor_lists_asks_addressed_to_the_player()
    {
        var (state, round, entry) = RoundSetup();
        var askId = Asks.FromRound(At(state, T0), state.Players[0], round, entry).AskId;
        var pending = Assert.Single(Asks.PendingFor(state, "p2"));
        Assert.Equal(new AskRequest(askId, state.Players[0].Nick, state.Asks[0].Quote, T0.AddSeconds(15)), pending);
        Assert.Empty(Asks.PendingFor(state, "p1"));
    }

    [Fact]
    public void Gift_ask_to_a_classmate_who_left_resolves_at_once()
    {
        var state = ProbeTestKit.QuizState(3);
        var asker = state.Players[0];
        var gift = ProbeScheduler.Deliver(At(state, T0), asker, ProbeKind.Gift, false)!;
        var classmateNick = state.FindPlayer(gift.ClassmateId!)!.Nick;
        state.Players.RemoveAll(p => p.PlayerId == gift.ClassmateId);
        _out.Clear();

        var result = ProbeFlow.Act(At(state, T0.AddSeconds(1)), asker, gift.ProbeId, ProbeAction.Ask);

        Assert.NotNull(result.AskId);
        Assert.Empty(state.Asks);
        Assert.Equal(new AskResolved(result.AskId!, classmateNick, null, 0), Assert.Single(_out.Log).Payload);
        Assert.Equal(Outcome.Verified, asker.EventLog.Single().Outcome);
    }
}
