// Owner: rooms-hub. Thin: validate shape → resolve room + caller → send command → map GameException.
// Error policy per method: ARCHITECTURE.md "Hub error policy" (= contracts/fixtures/hub-errors.json).
// Check order: rateLimited (where listed) → invalid (shape, not joined, role) → room resolution → the room's rules.

using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Rooms;
using Microsoft.AspNetCore.SignalR;
using ConnectionInfo = Hacek.Api.Infrastructure.Rooms.ConnectionInfo;

namespace Hacek.Api.Features.Game;

/// <summary>/hub/game. Untyped Hub: host and player event sets differ, so events go out through
/// SignalRRoomOutput with names from IHostClient / IPlayerClient. Caller identity = ConnectionMap (authoritative)
/// cached in Context.Items.</summary>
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

    private readonly RoomRegistry _registry;
    private readonly ConnectionMap _connections;
    private readonly HubRateLimiter _limiter;
    private readonly ReactRateLimiter _reactLimiter;
    private readonly ILogger<GameHub> _logger;

    public GameHub(RoomRegistry registry, ConnectionMap connections, HubRateLimiter limiter, ReactRateLimiter reactLimiter,
        ILogger<GameHub> logger)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(limiter);
        ArgumentNullException.ThrowIfNull(reactLimiter);
        ArgumentNullException.ThrowIfNull(logger);
        _registry = registry;
        _connections = connections;
        _limiter = limiter;
        _reactLimiter = reactLimiter;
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

        var room = await ResolveByCodeAsync(code);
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
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new RerollNickCmd(playerId));
    }

    public Task<SetAvatarResult> SetAvatar(AvatarChoice choice)
    {
        RateLimit();
        Require(HubValidation.IsAvatarChoice(choice));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new SetAvatarCmd(playerId, choice));
    }

    public async Task SetWorlds(IReadOnlyList<World> worlds)
    {
        RateLimit();
        Require(HubValidation.IsWorldSet(worlds));
        var (room, playerId) = ResolvePlayer();
        await SendAsync(room, new SetWorldsCmd(playerId, [.. worlds]));
    }

    public Task<AnswerAck> Answer(string roundId, Answer answer)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId) && HubValidation.IsAnswer(answer));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new AnswerCmd(playerId, roundId, answer));
    }

    public Task<VerifyResult> Verify(string roundId, string? cardId)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId) && (cardId is null || HubValidation.IsId(cardId)));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new VerifyCmd(playerId, roundId, cardId));
    }

    public Task<AskFriendResult> AskFriend(string roundId)
    {
        RateLimit();
        Require(HubValidation.IsId(roundId));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new AskFriendCmd(playerId, roundId));
    }

    public Task<RespondAskResult> RespondAsk(string askId, bool sentIt)
    {
        RateLimit();
        Require(HubValidation.IsId(askId));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new RespondAskCmd(playerId, askId, sentIt));
    }

    public Task<ChestItem> OpenChest(string chestId, int slot)
    {
        RateLimit();
        Require(HubValidation.IsId(chestId) && HubValidation.IsSlot(slot));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new OpenChestCmd(playerId, chestId, slot));
    }

    public Task<BuyResult> Buy(ShopItemId itemId)
    {
        RateLimit();
        Require(HubValidation.IsDefined(itemId));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new BuyCmd(playerId, itemId));
    }

    public Task<ProbeActionResult> ProbeAction(string probeId, ProbeAction action)
    {
        RateLimit();
        Require(HubValidation.IsId(probeId) && HubValidation.IsDefined(action));
        var (room, playerId) = ResolvePlayer();
        return SendAsync(room, new ProbeActionCmd(playerId, probeId, action));
    }

    /// <summary>Never rejects: over its own rate limit (not the gameplay bucket), malformed, not joined or room
    /// gone → dropped silently.</summary>
    public Task React(Emoji emoji)
    {
        if (!_reactLimiter.TryAcquire(ConnectionId) || !HubValidation.IsDefined(emoji))
            return Task.CompletedTask;
        if (_connections.Get(ConnectionId) is { Role: ConnectionRole.Player, PlayerId: { } playerId } caller)
            _registry.TryGet(caller.Code)?.Post(new ReactCmd(playerId, emoji));
        return Task.CompletedTask;
    }

    public async Task HelpRequest()
    {
        RateLimit();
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

        var room = await ResolveByCodeAsync(normalized);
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
        return HostCommand(new KickCmd(playerId));
    }

    public Task EndLesson() => HostCommand(new EndLessonCmd());

    // ───────────────────────── Connection lifetime ─────────────────────────

    public override Task OnDisconnectedAsync(Exception? exception)
    {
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

    /// <summary>Join/HostJoin: the room by code (restored from its snapshot if needed).</summary>
    private async Task<Room> ResolveByCodeAsync(string code) =>
        await _registry.GetOrRestoreAsync(code, Context.ConnectionAborted)
        ?? throw (_registry.IsEnded(code) ? HubErrorCode.RoomEnded : HubErrorCode.RoomNotFound).ToHubException();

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

    private async Task HostCommand(RoomRequest<Unit> command)
    {
        var room = Resolve(ConnectionRole.Host, out _);
        await SendAsync(room, command);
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
