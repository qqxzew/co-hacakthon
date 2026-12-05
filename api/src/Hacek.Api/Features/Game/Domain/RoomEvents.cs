// Typed envelopes for IRoomOutput. Each factory pairs the exact event name (realtime.ts HostEvents /
// PlayerEvents, = IHostClient / IPlayerClient method name) with its payload record from Contracts.cs, so a
// payload can never go out under the wrong name. Payload is null for events without arguments.

namespace Hacek.Api.Features.Game.Domain;

public sealed record HostEvent(string Name, object? Payload)
{
    public static HostEvent PlayerJoined(PlayerPublic p) => new(nameof(IHostClient.PlayerJoined), p);
    public static HostEvent PlayerLeft(PlayerLeft e) => new(nameof(IHostClient.PlayerLeft), e);
    public static HostEvent PlayerUpdated(PlayerPublic p) => new(nameof(IHostClient.PlayerUpdated), p);
    public static HostEvent PhaseChanged(PhaseChanged e) => new(nameof(IHostClient.PhaseChanged), e);
    public static HostEvent RoundStartedHost(RoundStartedHost e) => new(nameof(IHostClient.RoundStartedHost), e);
    public static HostEvent AnswerCount(AnswerCount e) => new(nameof(IHostClient.AnswerCount), e);
    public static HostEvent RoundEndedHost(RoundEndedHost e) => new(nameof(IHostClient.RoundEndedHost), e);
    public static HostEvent Leaderboard(Leaderboard e) => new(nameof(IHostClient.Leaderboard), e);
    public static HostEvent ShopOpened(ShopOpenedHost e) => new(nameof(IHostClient.ShopOpened), e);
    public static HostEvent ShopClosed() => new(nameof(IHostClient.ShopClosed), null);
    public static HostEvent EmojiBurst(EmojiBurst e) => new(nameof(IHostClient.EmojiBurst), e);
    public static HostEvent RevealHost(RevealHost e) => new(nameof(IHostClient.RevealHost), e);
    public static HostEvent Paused(Paused e) => new(nameof(IHostClient.Paused), e);
}

public sealed record PlayerEvent(string Name, object? Payload)
{
    public static PlayerEvent PhaseChanged(PhaseChanged e) => new(nameof(IPlayerClient.PhaseChanged), e);
    public static PlayerEvent RoundStartedPlayer(RoundStartedPlayer e) => new(nameof(IPlayerClient.RoundStartedPlayer), e);
    public static PlayerEvent RoundEndedPlayer(RoundEndedPlayer e) => new(nameof(IPlayerClient.RoundEndedPlayer), e);
    public static PlayerEvent Leaderboard(Leaderboard e) => new(nameof(IPlayerClient.Leaderboard), e);
    public static PlayerEvent ShopOpened(ShopOpenedPlayer e) => new(nameof(IPlayerClient.ShopOpened), e);
    public static PlayerEvent ShopClosed() => new(nameof(IPlayerClient.ShopClosed), null);
    public static PlayerEvent Inventory(Inventory e) => new(nameof(IPlayerClient.Inventory), e);
    public static PlayerEvent Probe(Probe e) => new(nameof(IPlayerClient.Probe), e);
    public static PlayerEvent ProbeClosed(ProbeClosed e) => new(nameof(IPlayerClient.ProbeClosed), e);
    public static PlayerEvent AskRequest(AskRequest e) => new(nameof(IPlayerClient.AskRequest), e);
    public static PlayerEvent AskResolved(AskResolved e) => new(nameof(IPlayerClient.AskResolved), e);
    public static PlayerEvent Locked(Locked e) => new(nameof(IPlayerClient.Locked), e);
    public static PlayerEvent RevealPlayer(RevealPlayer e) => new(nameof(IPlayerClient.RevealPlayer), e);
    public static PlayerEvent Kicked() => new(nameof(IPlayerClient.Kicked), null);
    public static PlayerEvent Paused(Paused e) => new(nameof(IPlayerClient.Paused), e);
}
