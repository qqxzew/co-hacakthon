// Owner: rooms-hub. Thin: validate shape → resolve room + caller → send command → map GameException.
// Error policy per method: ARCHITECTURE.md "Hub error policy" (= contracts/fixtures/hub-errors.json).
// Check order: rateLimited (where listed) → invalid (shape, not joined, role) → room resolution → the room's rules.

using System.Runtime.CompilerServices;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.SignalR;
using ConnectionInfo = Hacek.Api.Infrastructure.Rooms.ConnectionInfo;

namespace Hacek.Api.Features.Game;

/// <summary>/hub/game. Untyped Hub: host and player event sets differ, so events go out through
/// SignalRRoomOutput with names from IHostClient / IPlayerClient. Caller identity = ConnectionMap (authoritative)
/// cached in Context.Items.
/// Several replicas (ARCHITECTURE.md "Multi-replica"): a call for a room another replica owns is forwarded whole
/// (method + arguments) over the command bus and runs this same code there, against the owner's ConnectionMap
/// (<see cref="RemoteRoomCalls"/>); this replica only keeps which room the connection joined (RouteKey).</summary>
public sealed class GameHub : Hub, IPlayerHub, IHostHub
{
    /// <summary>Context.Items key: the code of the room this connection joined (cache only; tells a closed room
    /// ('roomEnded') apart from a never-joined or kicked connection ('invalid') once the map entry is gone).</summary>
    private const string CodeKey = "hacek.code";

    /// <summary>Context.Items key: the sessionId this connection joined with (process memory only, never logged).</summary>
    private const string SessionKey = "hacek.session";

    /// <summary>Context.Items key: (code, role) of the last Join/HostJoin sent to a room. If the socket drops while
    /// that command is still queued, OnDisconnectedAsync must still undo what the late Join attaches.</summary>
    private const string PendingKey = "hacek.pending";

    /// <summary>Context.Items key: the code of the room on another replica this connection joined through the bus.</summary>
    private const string RouteKey = "hacek.route";

    /// <summary>Context.Items key: codes whose owner replicas saw a call of this connection (they get its disconnect).</summary>
    private const string RoutesKey = "hacek.routes";

    /// <summary>How long a connection unknown to its room's new owner stays open after its 'invalid' reply.</summary>
    private static readonly TimeSpan ForwardedAbortDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>Join/HostJoin: how often a lost restore race re-reads the owner before giving up.</summary>
    private const int OwnerRetries = 3;

    private readonly RoomRegistry _registry;
    private readonly ConnectionMap _connections;
    private readonly HubRateLimiter _limiter;
    private readonly ReactRateLimiter _reactLimiter;
    private readonly ICommandBus _bus;
    private readonly LiveConnections _live;
    private readonly ILogger<GameHub> _logger;

    public GameHub(RoomRegistry registry, ConnectionMap connections, HubRateLimiter limiter, ReactRateLimiter reactLimiter,
        ICommandBus bus, LiveConnections live, ILogger<GameHub> logger)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(limiter);
        ArgumentNullException.ThrowIfNull(reactLimiter);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(logger);
        _registry = registry;
        _connections = connections;
        _limiter = limiter;
        _reactLimiter = reactLimiter;
        _bus = bus;
        _live = live;
        _logger = logger;
    }

    private string ConnectionId => Context.ConnectionId;

    // ───────────────────────── PlayerHub ─────────────────────────

    public async Task<JoinResult> Join(JoinRequest req)
    {
        RateLimit();
        Require(req is not null
                && HubValidation.IsSessionId(req.SessionId)
                && HubValidation.IsOptionalToken(req.TeacherToken));
        // A connection the teacher kicked can't come back as a new player on the same socket.
        if (_connections.IsKicked(ConnectionId))
            throw HubErrorCode.Kicked.ToHubException();
        var code = HubValidation.NormalizeCode(req!.Code) ?? throw HubErrorCode.RoomNotFound.ToHubException();
        // A host connection can't become a player; a player connection stays in its room and its identity
        // (repeating Join with the same session = resume; another session would hijack the connection's groups).
        Require(_connections.Get(ConnectionId) is not { } known
                || (known.Role == ConnectionRole.Player && known.Code == code
                    && Context.Items.TryGetValue(SessionKey, out var joinedAs) && joinedAs as string == req.SessionId));
        var (forwarded, room) = await ResolveJoinAsync<JoinResult>(code, nameof(Join), req with { Code = code });
        if (forwarded is not null)
            return forwarded;

        Context.Items.Remove(RouteKey);
        Context.Items[PendingKey] = (code, ConnectionRole.Player);
        var result = await SendAsync(room, new JoinCmd(req with { Code = code }, ConnectionId));
        Context.Items[CodeKey] = code;
        Context.Items[SessionKey] = req.SessionId;
        var resync = new ResyncConnectionCmd(ConnectionId, ConnectionRole.Player, result.Player.PlayerId);
        AfterAck.Run(result, () => room.Post(resync)); // the resync follows the JoinResult on the wire
        return result;
    }

    public Task<RerollNickResult> RerollNick()
    {
        RateLimit();
        if (RemoteRoute() is { } remote)
            return ForwardAsync<RerollNickResult>(remote, nameof(RerollNick));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new RerollNickCmd(playerId));
    }

    public Task<SetAvatarResult> SetAvatar(AvatarChoice choice)
    {
        RateLimit();
        Require(HubValidation.IsAvatarChoice(choice));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<SetAvatarResult>(remote, nameof(SetAvatar), choice);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new SetAvatarCmd(playerId, choice));
    }

    public async Task SetWorlds(IReadOnlyList<World> worlds)
    {
        RateLimit();
        Require(HubValidation.IsWorldSet(worlds));
        if (RemoteRoute() is { } remote)
        {
            await ForwardVoidAsync(remote, nameof(SetWorlds), worlds);
            return;
        }
        var (room, playerId) = ResolvePlayer();
        await SendAsync(room, new SetWorldsCmd(playerId, [.. worlds]));
    }

    public Task<AnswerAck> Answer(string roundId, Answer answer)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId) && HubValidation.IsAnswer(answer));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<AnswerAck>(remote, nameof(Answer), roundId, answer);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new AnswerCmd(playerId, roundId, answer));
    }

    public Task<VerifyResult> Verify(string roundId, string? cardId)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId) && (cardId is null || HubValidation.IsId(cardId)));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<VerifyResult>(remote, nameof(Verify), roundId, cardId);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new VerifyCmd(playerId, roundId, cardId));
    }

    public Task<AskFriendResult> AskFriend(string roundId)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<AskFriendResult>(remote, nameof(AskFriend), roundId);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new AskFriendCmd(playerId, roundId));
    }

    public Task<RespondAskResult> RespondAsk(string askId, bool sentIt)
    {
        RateLimit();
        Require(HubValidation.IsId(askId));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<RespondAskResult>(remote, nameof(RespondAsk), askId, sentIt);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new RespondAskCmd(playerId, askId, sentIt));
    }

    public Task<ChestItem> OpenChest(string chestId, int slot)
    {
        RateLimit();
        Require(HubValidation.IsId(chestId) && HubValidation.IsSlot(slot));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<ChestItem>(remote, nameof(OpenChest), chestId, slot);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new OpenChestCmd(playerId, chestId, slot));
    }

    public Task<BuyResult> Buy(ShopItemId itemId)
    {
        RateLimit();
        Require(HubValidation.IsDefined(itemId));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<BuyResult>(remote, nameof(Buy), itemId);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new BuyCmd(playerId, itemId));
    }

    public Task<ProbeActionResult> ProbeAction(string probeId, ProbeAction action)
    {
        RateLimit();
        Require(HubValidation.IsId(probeId) && HubValidation.IsDefined(action));
        if (RemoteRoute() is { } remote)
            return ForwardAsync<ProbeActionResult>(remote, nameof(ProbeAction), probeId, action);
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new ProbeActionCmd(playerId, probeId, action));
    }

    /// <summary>Never rejects: over its own rate limit (not the gameplay bucket), malformed, not joined or room
    /// gone → dropped silently.</summary>
    public Task React(Emoji emoji)
    {
        if (!_reactLimiter.TryAcquire(ConnectionId) || !HubValidation.IsDefined(emoji))
            return Task.CompletedTask;
        if (RemoteRoute() is { } remote)
        {
            _bus.Post(remote, HubCallCodec.Post(nameof(React), ConnectionId, emoji));
            return Task.CompletedTask;
        }
        if (_connections.Get(ConnectionId) is { Role: ConnectionRole.Player, PlayerId: { } playerId } caller)
            _registry.TryGet(caller.Code)?.Post(new ReactCmd(playerId, emoji));
        return Task.CompletedTask;
    }

    public async Task HelpRequest()
    {
        RateLimit();
        if (RemoteRoute() is { } remote)
        {
            await ForwardVoidAsync(remote, nameof(HelpRequest));
            return;
        }
        var (room, playerId) = ResolvePlayer();
        await SendAsync(room, new HelpRequestCmd(playerId));
    }

    // ───────────────────────── HostHub ─────────────────────────

    public async Task<HostState> HostJoin(string code, string hostToken)
    {
        RateLimit();
        Require(HubValidation.IsToken(hostToken));
        var normalized = HubValidation.NormalizeCode(code) ?? throw HubErrorCode.RoomNotFound.ToHubException();
        // A player connection can't become the host; a host connection stays in its room.
        Require(_connections.Get(ConnectionId) is not { } known || (known.Role == ConnectionRole.Host && known.Code == normalized));
        var (forwarded, room) = await ResolveJoinAsync<HostState>(normalized, nameof(HostJoin), normalized, hostToken);
        if (forwarded is not null)
            return forwarded;

        Context.Items.Remove(RouteKey);
        Context.Items[PendingKey] = (normalized, ConnectionRole.Host);
        var result = await SendAsync(room, new HostJoinCmd(hostToken, ConnectionId));
        Context.Items[CodeKey] = normalized;
        var resync = new ResyncConnectionCmd(ConnectionId, ConnectionRole.Host, null);
        AfterAck.Run(result, () => room.Post(resync)); // the resync follows the HostState on the wire
        return result;
    }

    public Task StartVideo() => HostCommand(new StartVideoCmd());

    public Task StartQuiz() => HostCommand(new StartQuizCmd());

    public Task Pause() => HostCommand(new PauseCmd());

    public Task Resume() => HostCommand(new ResumeCmd());

    public Task SkipRound() => HostCommand(new SkipRoundCmd());

    public Task RevealNow() => HostCommand(new RevealNowCmd());

    public Task StartWarm() => HostCommand(new StartWarmCmd());

    public Task Kick(string playerId)
    {
        Require(HubValidation.IsId(playerId));
        return RemoteRoute() is { } remote
            ? ForwardVoidAsync(remote, nameof(Kick), playerId)
            : LocalHostCommand(new KickCmd(playerId));
    }

    public Task EndLesson() => HostCommand(new EndLessonCmd());

    // ───────────────────────── Connection lifetime ─────────────────────────

    public override Task OnConnectedAsync()
    {
        _live.Add(Context);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (!IsForwardedCall)
        {
            _live.Remove(ConnectionId);
            // Owners on other replicas drop what they hold for this connection (map entry, groups, the player's
            // connected flag), exactly as below for a local room.
            if (Context.Items.TryGetValue(RoutesKey, out var r) && r is HashSet<string> routed)
            {
                foreach (var code in routed)
                    _bus.Post(code, HubCallCodec.DisconnectedOf(ConnectionId));
            }
        }

        (string Code, ConnectionRole Role)? pending =
            Context.Items.TryGetValue(PendingKey, out var p) && p is ValueTuple<string, ConnectionRole> tuple ? tuple : null;
        // Gone before removed: a Join/HostJoin still queued in the room must not re-add this connection.
        if (pending is not null)
            _connections.MarkGone(ConnectionId);
        var caller = _connections.Get(ConnectionId);
        _connections.Remove(ConnectionId);
        _connections.ForgetKicked(ConnectionId);
        _limiter.Forget(ConnectionId);
        _reactLimiter.Forget(ConnectionId);
        if (caller is not null)
            _registry.TryGet(caller.Code)?.Post(new DisconnectedCmd(ConnectionId, caller.Role, caller.PlayerId));
        else if (pending is { Role: ConnectionRole.Player } joining)
        {
            // Posted after the queued Join (one FIFO inbox): the room drops what that Join recorded.
            _registry.TryGet(joining.Code)?.Post(new DisconnectedCmd(ConnectionId, ConnectionRole.Player, null));
        }
        return base.OnDisconnectedAsync(exception);
    }

    // ───────────────────────── Helpers ─────────────────────────

    private void RateLimit()
    {
        if (!_limiter.TryAcquire(ConnectionId))
            throw HubErrorCode.RateLimited.ToHubException();
    }

    private static void Require(bool shapeOk)
    {
        if (!shapeOk)
            throw HubErrorCode.Invalid.ToHubException();
    }

    /// <summary>Join/HostJoin: the owner's reply when another replica runs the room, else the local room (restored
    /// from its snapshot if needed). A local restore that loses the lease race (another replica took the room a moment
    /// ago) re-reads the owner and forwards there; only a code with no room anywhere is 'roomNotFound'.</summary>
    private async Task<(T? Forwarded, Room Room)> ResolveJoinAsync<T>(string code, string method, params object?[] args)
        where T : class
    {
        for (var attempt = 0; ; attempt++)
        {
            if (await TryForwardJoinAsync<T>(code, method, args) is { } forwarded)
                return (forwarded, null!);
            var lookup = await _registry.LookupAsync(code, Context.ConnectionAborted);
            if (lookup.Room is { } room)
                return (null, room);
            if (!lookup.OwnedElsewhere)
                throw (_registry.IsEnded(code) ? HubErrorCode.RoomEnded : HubErrorCode.RoomNotFound).ToHubException();
            if (attempt >= OwnerRetries || !_bus.IsActive)
            {
                // The room lives on but its owner can't be reached from here now: reconnect and join again.
                AbortSoon();
                throw HubErrorCode.Invalid.ToHubException();
            }
            try
            {
                await Task.Delay(RedisCommandBus.RetryDelay, Context.ConnectionAborted);
            }
            catch (OperationCanceledException)
            {
                throw HubErrorCode.Invalid.ToHubException(); // the caller is gone; nobody reads this
            }
        }
    }

    /// <summary>Every in-room method: the caller from the connection map; role must match; room gone → 'roomEnded'.</summary>
    private Room Resolve(ConnectionRole role, out ConnectionInfo caller)
    {
        var known = _connections.Get(ConnectionId);
        if (known is null)
        {
            // Map entry gone: closed room → 'roomEnded'; kicked or never joined → 'invalid'.
            if (Context.Items.TryGetValue(CodeKey, out var cached) && cached is string code && _registry.IsEnded(code))
                throw HubErrorCode.RoomEnded.ToHubException();
            throw HubErrorCode.Invalid.ToHubException();
        }

        if (known.Role != role)
            throw HubErrorCode.Invalid.ToHubException();
        caller = known;
        return _registry.TryGet(known.Code) ?? throw HubErrorCode.RoomEnded.ToHubException();
    }

    private (Room Room, string PlayerId) ResolvePlayer()
    {
        var room = Resolve(ConnectionRole.Player, out var caller);
        return (room, caller.PlayerId ?? throw HubErrorCode.Invalid.ToHubException());
    }

    private Task HostCommand(RoomRequest<Unit> command, [CallerMemberName] string method = "") =>
        RemoteRoute() is { } remote ? ForwardVoidAsync(remote, method) : LocalHostCommand(command);

    private async Task LocalHostCommand(RoomRequest<Unit> command)
    {
        var room = Resolve(ConnectionRole.Host, out _);
        await SendAsync(room, command);
    }

    // ───────────────────────── Forwarding (several replicas) ─────────────────────────

    /// <summary>This call was forwarded here by another replica: this replica owns the room; never forward again.</summary>
    private bool IsForwardedCall => Context.Items.ContainsKey(RemoteRoomCalls.ForwardedKey);

    /// <summary>The room on another replica this connection joined (it has no local identity), or null.</summary>
    private string? RemoteRoute() =>
        !IsForwardedCall && _connections.Get(ConnectionId) is null
        && Context.Items.TryGetValue(RouteKey, out var routed) && routed is string code
            ? code
            : null;

    /// <summary>Join/HostJoin: when another replica owns the room, run the call there. Null = handle it here (the room
    /// is local, free, or this replica restores it).</summary>
    private async Task<T?> TryForwardJoinAsync<T>(string code, string method, params object?[] args) where T : class
    {
        if (IsForwardedCall || _connections.Get(ConnectionId) is not null)
            return null;
        if (Context.Items.TryGetValue(RouteKey, out var routed) && routed is string joined && joined != code)
        {
            // A connection stays in the room it joined (as for a local room) unless that room has ended.
            if (!await _registry.IsEndedAnywhereAsync(joined, Context.ConnectionAborted))
                throw HubErrorCode.Invalid.ToHubException();
            Context.Items.Remove(RouteKey);
        }
        if (!_bus.IsActive || _registry.TryGet(code) is not null)
            return null;

        var reply = await SendRemoteAsync(code, HubCallCodec.Hub(method, ConnectionId, args));
        if (reply.Status == RemoteStatus.NotOwned)
            return null;
        var result = Unwrap<T>(reply) ?? throw HubErrorCode.Invalid.ToHubException();
        Context.Items[RouteKey] = code;
        // The owner holds the resync until this reply is written here (same order as for a local room).
        if (reply.CallId is { } callId)
            AfterAck.Run(result, () => _bus.Post(code, HubCallCodec.AckOf(ConnectionId, callId)));
        return result;
    }

    private async Task<T> ForwardAsync<T>(string code, string method, params object?[] args)
    {
        var reply = await SendRemoteAsync(code, HubCallCodec.Hub(method, ConnectionId, args));
        if (reply.Status == RemoteStatus.NotOwned)
            await OwnerGoneAsync(code);
        return Unwrap<T>(reply)!;
    }

    private async Task ForwardVoidAsync(string code, string method, params object?[] args)
    {
        var reply = await SendRemoteAsync(code, HubCallCodec.Hub(method, ConnectionId, args));
        if (reply.Status == RemoteStatus.NotOwned)
            await OwnerGoneAsync(code);
        Unwrap<object>(reply);
    }

    private async Task<RemoteReply> SendRemoteAsync(string code, RemoteRequest request)
    {
        if (!Context.Items.TryGetValue(RoutesKey, out var r) || r is not HashSet<string> routed)
            Context.Items[RoutesKey] = routed = new HashSet<string>(StringComparer.Ordinal);
        routed.Add(code);
        try
        {
            return await _bus.SendAsync(code, request, Context.ConnectionAborted);
        }
        catch (OperationCanceledException)
        {
            throw HubErrorCode.Invalid.ToHubException(); // the caller is gone; nobody reads this
        }
    }

    /// <summary>The joined room's owner is gone (lease released or expired). Ended → 'roomEnded'. Otherwise the room
    /// is free or was restored elsewhere and does not know this connection: close it, so the client reconnects and
    /// joins again with its sessionId (the room resumes the player).</summary>
    private async Task OwnerGoneAsync(string code)
    {
        Context.Items.Remove(RouteKey);
        if (await _registry.IsEndedAnywhereAsync(code, Context.ConnectionAborted))
            throw HubErrorCode.RoomEnded.ToHubException();
        AbortSoon();
        throw HubErrorCode.Invalid.ToHubException();
    }

    /// <summary>Closes this connection shortly after the current reply ('invalid') has been written, so the client
    /// sees the error, then reconnects and joins again.</summary>
    private void AbortSoon()
    {
        var context = Context;
        _ = Task.Delay(ForwardedAbortDelay).ContinueWith(_ => context.Abort(), TaskScheduler.Default);
    }

    /// <summary>The owner's verdict as this method's outcome.</summary>
    private T? Unwrap<T>(RemoteReply reply)
    {
        switch (reply.Status)
        {
            case RemoteStatus.Ok:
                return HubCallCodec.Read<T>(reply.Result);
            case RemoteStatus.Error:
                throw new HubException(reply.Error ?? HubErrorCode.Invalid.WireName());
            case RemoteStatus.Unknown:
                // Ownership moved and the new owner never saw this connection: reconnect and join again.
                Context.Items.Remove(RouteKey);
                AbortSoon();
                throw HubErrorCode.Invalid.ToHubException();
            default:
                throw HubErrorCode.Invalid.ToHubException();
        }
    }

    /// <summary>Sends to the room and maps its GameException to the wire code. Nothing else leaks: any other
    /// failure is logged by type and becomes 'invalid'.</summary>
    private async Task<T> SendAsync<T>(Room room, RoomRequest<T> command)
    {
        try
        {
            return await room.SendAsync(command, Context.ConnectionAborted);
        }
        catch (GameException ex)
        {
            throw ex.Code.ToHubException();
        }
        catch (OperationCanceledException) when (Context.ConnectionAborted.IsCancellationRequested)
        {
            throw HubErrorCode.Invalid.ToHubException(); // the caller is gone; nobody reads this
        }
        catch (Exception ex) when (ex is not HubException)
        {
            _logger.LogError("Room {Code}: {Command} failed in the hub ({ErrorType})", room.Code, command.GetType().Name, ex.GetType().Name);
            throw HubErrorCode.Invalid.ToHubException();
        }
    }
}
