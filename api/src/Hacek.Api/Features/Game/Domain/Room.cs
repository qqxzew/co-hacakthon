// Owner: integrator. The room actor (ARCHITECTURE.md "Room actor"). The loop, timer and snapshot mechanics
// are final; the Handle* methods are the integration work: each one validates (GameException), then calls the
// slice modules (Rounds/, Scoring/, Probes/, Reveal/, LessonScheduler) and emits events through ctx.Out.

using System.Threading.Channels;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Time;
using Hacek.Engine;
using Microsoft.Extensions.Logging;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>Collaborators of one room. Content is the snapshot taken at creation/restore.</summary>
public sealed record RoomDeps(
    IClock Clock,
    ITimerFactory Timers,
    IRoomOutput Output,
    ISnapshotStore Snapshots,
    IEngine Engine,
    ContentSnapshot Content,
    GameOptions Options,
    IRoomLifetime Lifetime,
    ILogger Logger);

/// <summary>
/// One lesson = one actor. A single reader drains an unbounded channel; every state mutation happens on that
/// loop, so there are no locks. After each processed command: mark the snapshot dirty (unless read-only or
/// rejected), reply, re-arm the one timer at <see cref="Deadlines.Next"/>. Snapshots are serialized on the loop
/// but written by a background writer (latest wins), so a slow Redis never delays answers or deadlines.
/// </summary>
public sealed partial class Room : IAsyncDisposable
{
    private static readonly TimeSpan MinRetry = TimeSpan.FromMilliseconds(100);

    /// <summary>Upper bound of the retry back-off after a failing Tick.</summary>
    private static readonly TimeSpan MaxRetry = TimeSpan.FromSeconds(5);

    /// <summary>Consecutive failing Ticks after which the quiz is cut to the reveal (the lesson must not hang).</summary>
    private const int TickFailuresBeforeRecovery = 3;

    private readonly Channel<RoomCommand> _inbox =
        Channel.CreateUnbounded<RoomCommand>(new UnboundedChannelOptions { SingleReader = true });
    private readonly RoomDeps _deps;
    private readonly RoomState _state;
    private readonly SeededRandom _rng;
    private readonly SnapshotWriter _writer;
    private IDisposable? _timer;
    private DateTimeOffset? _timerDueAt;
    private IDisposable? _flushTimer;
    private bool _dirty;
    private int _tickFailures;
    private long _unexpectedFailures;
    private Task _loop = Task.CompletedTask;
    private int _started;

    /// <param name="state">A fresh state (RoomStateFactory.New) or a restored snapshot. Owned by the room from now on.</param>
    public Room(RoomState state, RoomDeps deps)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(deps);
        _state = state;
        _deps = deps;
        _rng = new SeededRandom(state.Rng);
        Code = state.Code;
        _writer = new SnapshotWriter(state.Code, deps.Snapshots, deps.Logger);
    }

    public string Code { get; }

    /// <summary>Starts the loop and posts one Tick, which processes deadlines that passed while the room was not
    /// running (restore) and arms the timer.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return;
        _loop = Task.Run(RunAsync);
        Post(new TickCmd());
    }

    /// <summary>Enqueues a command. After the room closed, the command fails with 'roomEnded'.</summary>
    public bool Post(RoomCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_inbox.Writer.TryWrite(command))
            return true;
        command.Fail(new GameException(HubErrorCode.RoomEnded));
        return false;
    }

    /// <summary>Enqueues a request and awaits its reply (result or GameException).</summary>
    public async Task<T> SendAsync<T>(RoomRequest<T> command, CancellationToken ct = default)
    {
        Post(command);
        return await command.Reply.Task.WaitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Completes when every command posted before it has been processed and the resulting state has been
    /// written to the snapshot store.</summary>
    public Task DrainAsync(CancellationToken ct = default) => SendAsync(new DrainCmd(), ct);

    /// <summary>Process shutdown: stops the loop, writes the latest state and keeps the snapshot (another start can
    /// restore it).</summary>
    public async ValueTask DisposeAsync()
    {
        _inbox.Writer.TryComplete();
        await _loop.ConfigureAwait(false);
        _timer?.Dispose();
        _flushTimer?.Dispose();
        if (_dirty && !_writer.Closed)
            FlushSnapshot();
        await _writer.WhenIdle().ConfigureAwait(false);
    }

    private async Task RunAsync()
    {
        await foreach (var command in _inbox.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (command is TickCmd)
            {
                // A one-shot timer that fired is disarmed: Rearm must schedule again even for the same deadline
                // (a Tick that ran a little early leaves the deadline unchanged).
                _timer?.Dispose();
                _timer = null;
                _timerDueAt = null;
            }
            if (command is FlushSnapshotCmd)
            {
                _flushTimer?.Dispose();
                _flushTimer = null;
                if (_dirty)
                    FlushSnapshot();
                continue;
            }

            var ctx = new RoomContext(_state, RoomClock.Truncate(_deps.Clock.UtcNow), _rng,
                _deps.Content, _deps.Output, _deps.Options, _deps.Engine);
            var before = Marker.Of(_state);
            object? result = null;
            Exception? error = null;
            var recovered = false;
            try
            {
                result = Dispatch(ctx, command);
                if (command is TickCmd)
                    _tickFailures = 0;
            }
            catch (GameException ex)
            {
                error = ex;
            }
            catch (Exception ex)
            {
                error = new GameException(HubErrorCode.Invalid);
                recovered = OnUnexpectedFailure(ctx, command, ex);
            }

            if (ctx.CloseRequested)
            {
                Reply(command, result, error);
                Close(ctx.ClosingReport);
                return;
            }

            if ((error is null && Mutates(command)) || recovered)
                MarkDirty(ctx.Now, immediate: recovered || Marker.Of(_state) != before);
            if (command is DrainCmd)
            {
                if (_dirty)
                    FlushSnapshot();
                await _writer.WhenIdle().ConfigureAwait(false);
            }
            Reply(command, result, error);
            Rearm(ctx.Now);
        }
    }

    private static void Reply(RoomCommand command, object? result, Exception? error)
    {
        if (error is null)
            command.Complete(result);
        else
            command.Fail(error);
    }

    /// <summary>Read-only commands and React (pending emoji counts are transient: losing them on a restore is
    /// harmless, and kids tap emoji far more often than anything else) never trigger a snapshot.</summary>
    private static bool Mutates(RoomCommand command) =>
        command is not (DrainCmd or GetRoomInfoCmd or GetReportCmd or ResyncConnectionCmd or ReactCmd);

    /// <summary>Structural changes (phase, quiz step, round, pause, roster) are written at once; everything else
    /// at most every SnapshotCoalesceMs.</summary>
    private void MarkDirty(DateTimeOffset now, bool immediate)
    {
        _dirty = true;
        var coalesce = _deps.Options.SnapshotCoalesceMs;
        if (immediate || coalesce <= 0)
        {
            FlushSnapshot();
            return;
        }
        _flushTimer ??= _deps.Timers.Schedule(now.AddMilliseconds(coalesce), () => Post(new FlushSnapshotCmd()));
    }

    /// <summary>Serializes on the loop (the state is only consistent here) and hands the bytes to the writer.</summary>
    private void FlushSnapshot()
    {
        _dirty = false;
        _flushTimer?.Dispose();
        _flushTimer = null;
        try
        {
            _writer.Submit(RoomStateJson.Serialize(_state), _state.ExpiresAt);
        }
        catch (Exception ex)
        {
            _deps.Logger.LogWarning("Room {Code}: snapshot not serialized ({ErrorType})", Code, ex.GetType().Name);
        }
    }

    /// <summary>A bug, not a rule violation. Logged by type and stack only (messages may contain ids or nicks,
    /// root CLAUDE.md rule 6), rate-limited; a Tick that keeps failing backs off and, after a few tries, cuts the
    /// quiz to the reveal so the lesson never hangs.</summary>
    /// <returns>True when the recovery moved the lesson on (the state must be written).</returns>
    private bool OnUnexpectedFailure(RoomContext ctx, RoomCommand command, Exception ex)
    {
        var n = ++_unexpectedFailures;
        if (n <= 3 || n % 100 == 0)
        {
            _deps.Logger.LogError("Room {Code}: {Command} failed with {ErrorType} ({Failures} so far) {Stack}",
                Code, command.GetType().Name, ex.GetType().Name, n, ex.StackTrace);
        }

        if (command is not TickCmd)
            return false;
        _tickFailures++;
        if (_tickFailures < TickFailuresBeforeRecovery || _state.Phase != Phase.Quiz)
            return false;
        try
        {
            EnterReveal(ctx);
            _tickFailures = 0;
            _deps.Logger.LogWarning("Room {Code}: quiz cut to the reveal after repeated failures", Code);
            return true;
        }
        catch (Exception recovery)
        {
            if (n <= 3)
                _deps.Logger.LogError("Room {Code}: reveal recovery failed with {ErrorType}", Code, recovery.GetType().Name);
            return false;
        }
    }

    private void Rearm(DateTimeOffset now)
    {
        var next = Deadlines.Next(_state, _deps.Options);
        if (next is { } due && due <= now)
            next = now + RetryDelay();
        if (_timer is not null && next == _timerDueAt)
            return;
        _timer?.Dispose();
        _timer = null;
        _timerDueAt = next;
        if (next is { } at)
            _timer = _deps.Timers.Schedule(at, () => Post(new TickCmd()));
    }

    /// <summary>100 ms, doubling per consecutive failing Tick up to 5 s (no hot retry loop on a deterministic bug).</summary>
    private TimeSpan RetryDelay()
    {
        if (_tickFailures <= 0)
            return MinRetry;
        var ms = MinRetry.TotalMilliseconds * Math.Pow(2, Math.Min(_tickFailures, 10));
        return TimeSpan.FromMilliseconds(Math.Min(ms, MaxRetry.TotalMilliseconds));
    }

    private void Close(Reports.Report? report)
    {
        _inbox.Writer.TryComplete();
        _timer?.Dispose();
        _timer = null;
        _flushTimer?.Dispose();
        _flushTimer = null;
        _dirty = false;
        while (_inbox.Reader.TryRead(out var pending))
            pending.Fail(new GameException(HubErrorCode.RoomEnded));
        var settled = _writer.Close();
        _deps.Output.Close();
        _deps.Lifetime.RoomClosed(new RoomClosure(Code, settled, report, report is null ? null : _state.HostTokenHash));
    }

    /// <summary>What decides "write the snapshot now" (see <see cref="MarkDirty"/>).</summary>
    private readonly record struct Marker(Phase Phase, QuizStep Step, string? RoundId, bool Paused, int Players)
    {
        public static Marker Of(RoomState s) =>
            new(s.Phase, s.Quiz.Step, s.Quiz.Current?.RoundId, s.Pause.IsPaused, s.Players.Count);
    }

    private object? Dispatch(RoomContext ctx, RoomCommand command) => command switch
    {
        // Player
        JoinCmd c => HandleJoin(ctx, c),
        RerollNickCmd c => HandleRerollNick(ctx, c),
        SetAvatarCmd c => HandleSetAvatar(ctx, c),
        SetWorldsCmd c => HandleSetWorlds(ctx, c),
        AnswerCmd c => HandleAnswer(ctx, c),
        VerifyCmd c => HandleVerify(ctx, c),
        AskFriendCmd c => HandleAskFriend(ctx, c),
        RespondAskCmd c => HandleRespondAsk(ctx, c),
        OpenChestCmd c => HandleOpenChest(ctx, c),
        BuyCmd c => HandleBuy(ctx, c),
        ProbeActionCmd c => HandleProbeAction(ctx, c),
        ReactCmd c => HandleReact(ctx, c),
        HelpRequestCmd c => HandleHelpRequest(ctx, c),
        // Host
        HostJoinCmd c => HandleHostJoin(ctx, c),
        StartVideoCmd c => HandleStartVideo(ctx, c),
        StartQuizCmd c => HandleStartQuiz(ctx, c),
        PauseCmd c => HandlePause(ctx, c),
        ResumeCmd c => HandleResume(ctx, c),
        SkipRoundCmd c => HandleSkipRound(ctx, c),
        RevealNowCmd c => HandleRevealNow(ctx, c),
        StartWarmCmd c => HandleStartWarm(ctx, c),
        KickCmd c => HandleKick(ctx, c),
        EndLessonCmd c => HandleEndLesson(ctx, c),
        // System
        TickCmd c => HandleTick(ctx, c),
        ResyncConnectionCmd c => HandleResync(ctx, c),
        DisconnectedCmd c => HandleDisconnected(ctx, c),
        GetRoomInfoCmd c => HandleGetRoomInfo(ctx, c),
        GetReportCmd c => HandleGetReport(ctx, c),
        DrainCmd => Unit.Value,
        _ => throw new GameException(HubErrorCode.Invalid),
    };

    // Handlers live in RoomHandlers.cs (partial).

    /// <summary>Posted by the coalescing timer: write the dirty state.</summary>
    private sealed record FlushSnapshotCmd : RoomCommand;
}

/// <summary>
/// The room's snapshot writer: one background worker writes the most recent serialized state (older pending
/// states are replaced, never queued). <see cref="Close"/> drops anything pending and returns the in-flight
/// write, so the registry deletes the keys only after the last write landed.
/// </summary>
internal sealed class SnapshotWriter(string code, ISnapshotStore store, ILogger logger)
{
    private readonly Lock _gate = new();
    private byte[]? _pending;
    private DateTimeOffset _pendingExpiresAt;
    private bool _running;
    private Task _worker = Task.CompletedTask;

    public bool Closed { get; private set; }

    public void Submit(byte[] json, DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            if (Closed)
                return;
            _pending = json;
            _pendingExpiresAt = expiresAt;
            if (_running)
                return;
            _running = true;
            _worker = Task.Run(RunAsync);
        }
    }

    /// <summary>Completes when nothing is pending or being written.</summary>
    public Task WhenIdle()
    {
        lock (_gate)
            return _running ? _worker : Task.CompletedTask;
    }

    /// <summary>No more writes; pending ones are dropped. Returns the in-flight write (if any).</summary>
    public Task Close()
    {
        lock (_gate)
        {
            Closed = true;
            _pending = null;
            return _running ? _worker : Task.CompletedTask;
        }
    }

    private async Task RunAsync()
    {
        while (true)
        {
            byte[] json;
            DateTimeOffset expiresAt;
            lock (_gate)
            {
                if (_pending is null || Closed)
                {
                    _running = false;
                    return;
                }
                json = _pending;
                expiresAt = _pendingExpiresAt;
                _pending = null;
            }

            try
            {
                await store.SaveAsync(code, json, expiresAt, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning("Room {Code}: snapshot not saved ({ErrorType})", code, ex.GetType().Name);
            }
        }
    }
}
