namespace Hacek.Api.Infrastructure.Realtime;

/// <summary>SignalR group names (api/CLAUDE.md "Room model"). The only place they are spelled out.</summary>
public static class HubGroups
{
    public static string Host(string code) => $"room:{code}:host";

    public static string Players(string code) => $"room:{code}:players";

    public static string Player(string code, string playerId) => $"player:{code}:{playerId}";
}
