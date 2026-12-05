using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Rounds;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Infrastructure;

namespace Hacek.Api.Tests.Game.Rounds;

/// <summary>A quiz-phase room with a recording output and a predictable engine, for driving single rounds.</summary>
public sealed class RoundHarness
{
    public RoundHarness(int players = 4, ContentSnapshot? content = null, bool teacher = false, ulong seed = 42)
    {
        State = TestKit.NewState(players, teacher: teacher, seed: seed);
        State.Phase = Phase.Quiz;
        Content = content ?? RoundTestContent.Full();
    }

    public RoomState State { get; }
    public TestEngine Engine { get; } = new();
    public RecordingRoomOutput Out { get; } = new();
    public ContentSnapshot Content { get; set; }
    public GameOptions Options { get; } = TestKit.FastOptions();
    public DateTimeOffset Now { get; set; } = TestKit.LessonStart;

    public RoundState Round => State.Quiz.Current ?? throw new InvalidOperationException("No round.");

    public PlayerState P(int n) => State.Players[n - 1];

    public RoomContext Ctx(DateTimeOffset? at = null) => TestKit.Context(State, at ?? Now, Engine, Content, Out, Options);

    /// <summary>Starts a round at Now and makes it current (step RoundOpen).</summary>
    public RoundState Start(RoundKind kind, RoundMode mode, int index = 1)
    {
        var slot = new PlannedRound { Index = index, Kind = kind, Mode = mode };
        if (State.Quiz.Plan.Rounds.Count == 0)
            State.Quiz.Plan.Rounds.Add(slot);
        var round = RoundFlow.Start(Ctx(), slot);
        State.Quiz.Current = round;
        State.Quiz.Step = QuizStep.RoundOpen;
        return round;
    }

    /// <summary>A moment inside the answer window: unlockAt + <paramref name="ms"/>.</summary>
    public DateTimeOffset At(int ms = 0) => Round.UnlockAt.AddMilliseconds(ms);

    public AnswerAck Answer(int player, Answer answer, int ms = 0) =>
        RoundFlow.Answer(Ctx(At(ms)), P(player), Round.RoundId, answer);

    public VerifyResult Verify(int player, string? cardId = null, int ms = 0) =>
        RoundFlow.Verify(Ctx(At(ms)), P(player), Round.RoundId, cardId);

    public RoundClose Close() => RoundFlow.Close(Ctx(Round.EndsAt), Round);

    public PlayerRoundState Entry(int player) => Round.Players[P(player).PlayerId];

    public AnswerKey Key(int player) => Round.KeyFor(Entry(player));

    public RoundContent ContentOf(int player) => Round.ContentFor(Entry(player));

    public Scenario ScenarioOf(int player) => ContentOf(player) switch
    {
        TapFlagContent c => c.Scenario,
        VarContent c => c.Scenario,
        LiveChatContent c => c.Scenario,
        BetContent c => c.Scenario,
        TeamContent c => c.Scenario,
        _ => throw new InvalidOperationException("No single scenario."),
    };

    public TapAnswer RightTap(int player) => new(Key(player).FlagZoneIds[0]);

    public TapAnswer WrongTap(int player) =>
        new(ScenarioOf(player).Items.SelectMany(i => i.Parts).First(z => !Key(player).FlagZoneIds.Contains(z.ZoneId)).ZoneId);

    public OptionAnswer RightOption(int player) => new(Key(player).CorrectOptionId!);

    public OptionAnswer WrongOption(int player)
    {
        var options = ContentOf(player) switch
        {
            LiveChatContent c => c.Replies,
            TeamContent c => c.Options,
            BetContent c => c.Options,
            DomainContent c => c.Options,
            _ => throw new InvalidOperationException(),
        };
        return new(options.First(o => o.OptionId != Key(player).CorrectOptionId).OptionId);
    }

    public SwipeAnswer Swipe(int player, int wrongCards = 0)
    {
        var cards = Key(player).Cards!;
        return new([.. cards.Select((c, i) => new SwipeMark(c.CardId, i < wrongCards ? !c.IsScam : c.IsScam))]);
    }

    public IReadOnlyList<RecordingRoomOutput.Sent> PlayerEvents(int player, string name) =>
        [.. Out.PlayerEvents(P(player).PlayerId).Where(e => e.Name == name)];

    public IReadOnlyList<RecordingRoomOutput.Sent> HostEvents(string name) =>
        [.. Out.HostEvents().Where(e => e.Name == name)];
}
