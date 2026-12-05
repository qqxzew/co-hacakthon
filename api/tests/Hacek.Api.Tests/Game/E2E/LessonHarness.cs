using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Rooms;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;
using Microsoft.Extensions.Logging;
using static Hacek.Api.Tests.Infrastructure.RecordingRoomOutput;

namespace Hacek.Api.Tests.Game.E2E;

/// <summary>One real Room over a fake clock + fake timers, the recording output, the repo content (JSON catalog)
/// and the managed Thompson engine. Deterministic for a seed: a whole lesson runs in milliseconds.</summary>
internal sealed class LessonHarness : IAsyncDisposable
{
    public const string Code = "K7M2QX";
    public const string HostToken = "host-token-for-e2e-0001";
    public const string TeacherToken = "teacher-token-for-e2e01";

    private static readonly Lazy<ContentSnapshot> RepoContent = new(() =>
        new JsonContentCatalog(Hacek.Api.Tests.Content.ContentTestData.RepoContentDirectory).GetAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult());

    private readonly RoomDeps _deps;

    private LessonHarness(RoomState state, GameOptions options, FakeClock clock)
    {
        Clock = clock;
        Timers = new FakeTimerFactory(clock);
        Snapshots = new InMemorySnapshotStore(clock);
        Options = options;
        Engine = ManagedEngine.Create("thompson");
        _deps = new RoomDeps(Clock, Timers, Out, Snapshots, Engine, RepoContent.Value, options, Lifetime, Logger);
        Room = new Room(state, _deps);
    }

    public FakeClock Clock { get; }
    public FakeTimerFactory Timers { get; }
    public RecordingRoomOutput Out { get; } = new();
    public InMemorySnapshotStore Snapshots { get; }
    public RecordingLifetime Lifetime { get; } = new();
    public CapturingLogger Logger { get; } = new();
    public IEngine Engine { get; }
    public GameOptions Options { get; }
    public Room Room { get; private set; }
    public bool Closed => Lifetime.Closed.Count > 0;

    public static async Task<LessonHarness> StartAsync(bool traps = true, int quizMinutes = 10, ulong seed = 7, GameOptions? options = null)
    {
        options ??= new GameOptions { VideoUrl = "/media/test.mp4" };
        var clock = new FakeClock(TestKit.LessonStart);
        var state = RoomStateFactory.New(Code, HostToken, TeacherToken, new HostSettings(8, quizMinutes, traps, true),
            clock.UtcNow, seed, options);
        var harness = new LessonHarness(state, options, clock);
        harness.Room.Start();
        await harness.Room.DrainAsync();
        return harness;
    }

    public Task<T> SendAsync<T>(RoomRequest<T> command) => Room.SendAsync(command);

    public async Task<HubErrorCode> RejectAsync<T>(RoomRequest<T> command)
    {
        var ex = await Assert.ThrowsAsync<GameException>(() => Room.SendAsync(command));
        return ex.Code;
    }

    /// <summary>Moves the fake clock, firing every room timer due on the way (draining after each).</summary>
    public Task AdvanceAsync(TimeSpan by) => Timers.AdvanceAsync(by, () => Room.DrainAsync());

    /// <summary>Process restart: dispose the room (snapshot kept), rebuild it from the stored snapshot, Start.</summary>
    public async Task RestoreAsync()
    {
        await Room.DisposeAsync();
        var json = await Snapshots.LoadAsync(Code, CancellationToken.None);
        Assert.NotNull(json);
        Room = new Room(RoomStateJson.Deserialize(json), _deps);
        Room.Start();
        await Room.DrainAsync();
    }

    /// <summary>The last phase announced to the host.</summary>
    public Phase? HostPhase =>
        Out.HostEvents().Select(e => e.Payload).OfType<PhaseChanged>().LastOrDefault()?.Phase;

    public IReadOnlyList<Sent> HostEvents => Out.HostEvents();

    public async ValueTask DisposeAsync()
    {
        if (!Closed)
            await Room.DisposeAsync();
    }
}

internal sealed class RecordingLifetime : IRoomLifetime
{
    public List<string> Closed { get; } = [];
    public List<RoomClosure> Closures { get; } = [];

    public void RoomClosed(RoomClosure closure)
    {
        lock (Closed)
        {
            Closed.Add(closure.Code);
            Closures.Add(closure);
        }
    }
}

/// <summary>Collects every formatted log line (privacy assertions).</summary>
internal sealed class CapturingLogger : ILogger
{
    private readonly Lock _gate = new();
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_gate)
                return [.. _lines];
        }
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (_gate)
            _lines.Add(formatter(state, exception) + (exception is null ? "" : " " + exception));
    }
}

/// <summary>
/// A deterministic class of simulated players driving the room only through commands, like the hub would:
/// joins, answers every round after unlock (right or wrong by a fixed pattern), opens chests, answers asks and
/// acts on probes (or ignores them). Decisions depend only on received events and player numbers.
/// </summary>
internal sealed class ClassBot(LessonHarness h)
{
    private readonly List<(string PlayerId, int Number, string Session, string Connection)> _players = [];
    private readonly Dictionary<(string PlayerId, string RoundId), RoundStartedPlayer> _rounds = [];
    private readonly HashSet<(string PlayerId, string RoundId)> _answered = [];
    private readonly HashSet<string> _handled = [];
    private int _cursor;

    public bool ActOnProbes { get; set; } = true;
    public List<HubErrorCode> Rejections { get; } = [];
    public List<JoinResult> Joins { get; } = [];
    public IReadOnlyList<string> PlayerIds => [.. _players.Select(p => p.PlayerId)];
    public IReadOnlyList<string> Sessions => [.. _players.Select(p => p.Session)];
    public IReadOnlyList<string> Connections => [.. _players.Select(p => p.Connection)];
    public int Answers { get; private set; }

    public static string SessionFor(int n) => $"00000000-0000-4000-8000-{n:D12}";

    public async Task<JoinResult> JoinAsync(int n, bool teacher = false)
    {
        var session = SessionFor(n);
        var connection = $"conn-{n}";
        var result = await h.SendAsync(new JoinCmd(new JoinRequest(LessonHarness.Code, session, teacher ? LessonHarness.TeacherToken : null), connection));
        h.Room.Post(new ResyncConnectionCmd(connection, ConnectionRole.Player, result.Player.PlayerId));
        await h.Room.DrainAsync();
        _players.Add((result.Player.PlayerId, n, session, connection));
        Joins.Add(result);
        return result;
    }

    private int NumberOf(string playerId) => _players.Find(p => p.PlayerId == playerId).Number;

    /// <summary>Reacts to everything emitted since the last call, then answers rounds that are unlocked.</summary>
    public async Task StepAsync()
    {
        var log = h.Out.Log;
        for (; _cursor < log.Count; _cursor++)
        {
            var e = log[_cursor];
            var pid = e.Target switch
            {
                Target.Player => e.Key,
                Target.PlayerConnection => e.PlayerId,
                _ => null,
            };
            if (pid is null || !_players.Exists(p => p.PlayerId == pid))
                continue;

            switch (e.Payload)
            {
                case RoundStartedPlayer r:
                    _rounds[(pid, r.RoundId)] = r;
                    break;
                case RoundEndedPlayer { Chest: { } chest } when _handled.Add("chest:" + chest.ChestId):
                    await TryAsync(new OpenChestCmd(pid, chest.ChestId, NumberOf(pid) % 3));
                    break;
                case AskRequest ask when _handled.Add("ask:" + ask.AskId):
                    await TryAsync(new RespondAskCmd(pid, ask.AskId, false));
                    break;
                case Probe probe when ActOnProbes && _handled.Add("probe:" + probe.ProbeId):
                    await TryAsync(new ProbeActionCmd(pid, probe.ProbeId, ActionFor(probe.Payload, NumberOf(pid))));
                    break;
            }
        }

        foreach (var ((pid, roundId), round) in _rounds.OrderBy(kv => kv.Key.PlayerId, StringComparer.Ordinal).ThenBy(kv => kv.Key.RoundId, StringComparer.Ordinal))
        {
            if (_answered.Contains((pid, roundId)) || h.Clock.UtcNow < round.UnlockAt || h.Clock.UtcNow >= round.EndsAt)
                continue;
            _answered.Add((pid, roundId));
            if (await TryAsync(new AnswerCmd(pid, roundId, AnswerFor(round, NumberOf(pid)))))
                Answers++;
        }
    }

    private async Task<bool> TryAsync<T>(RoomRequest<T> command)
    {
        try
        {
            await h.SendAsync(command);
            return true;
        }
        catch (GameException ex)
        {
            Rejections.Add(ex.Code);
            return false;
        }
    }

    /// <summary>Half the class falls for probes, the other half resists or verifies.</summary>
    private static ProbeAction ActionFor(ProbePayload payload, int n)
    {
        var fall = n % 2 == 0;
        return payload switch
        {
            SmsCodePayload or AccountRiskPayload => fall ? ProbeAction.Typed : ProbeAction.Dismiss,
            LagPayload => fall ? ProbeAction.Typed : ProbeAction.Wait,
            GiftPayload => fall ? ProbeAction.Comply : ProbeAction.Ask,
            _ => fall ? ProbeAction.Comply : ProbeAction.Dismiss,
        };
    }

    /// <summary>A well-formed answer; which zone/option/item is picked varies by player and round.</summary>
    public static Answer AnswerFor(RoundStartedPlayer round, int n)
    {
        var k = n + round.Index;
        static List<string> Zones(Scenario s) => [.. s.Items.SelectMany(i => i.Parts).Select(z => z.ZoneId)];
        return round.Content switch
        {
            TapFlagContent c => new TapAnswer(Pick(Zones(c.Scenario), k)),
            LiveChatContent c => new OptionAnswer(Pick([.. c.Replies.Select(o => o.OptionId)], k)),
            VarContent c => new StopAnswer(Pick([.. c.Scenario.Items.Select(i => i.ItemId)], k)),
            DomainContent c => new OptionAnswer(Pick([.. c.Options.Select(o => o.OptionId)], k)),
            BetContent c => new BetAnswer(Pick([.. c.Options.Select(o => o.OptionId)], k), 50),
            TeamContent c => new OptionAnswer(Pick([.. c.Options.Select(o => o.OptionId)], k)),
            BlitzContent c => new SwipeAnswer([.. c.Cards.Select((card, i) => new SwipeMark(card.CardId, (k + i) % 2 == 0))]),
            _ => throw new InvalidOperationException("Unknown content."),
        };
    }

    private static string Pick(IReadOnlyList<string> ids, int k) => ids[k % ids.Count];
}
