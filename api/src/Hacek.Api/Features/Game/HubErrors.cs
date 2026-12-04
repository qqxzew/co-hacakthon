using System.Text.Json;
using Microsoft.AspNetCore.SignalR;

namespace Hacek.Api.Features.Game;

/// <summary>realtime.ts: a rejected hub call is a HubException whose message is exactly the camelCase
/// <see cref="HubErrorCode"/> ('roomNotFound', 'kicked', ...). Clients treat any other message as 'invalid'.</summary>
public static class HubErrors
{
    private static readonly IReadOnlyDictionary<HubErrorCode, string> Names =
        Enum.GetValues<HubErrorCode>().ToDictionary(c => c, c => JsonNamingPolicy.CamelCase.ConvertName(c.ToString()));

    /// <summary>The wire string, e.g. <c>RoomNotFound</c> → <c>"roomNotFound"</c>.</summary>
    public static string WireName(this HubErrorCode code) => Names[code];

    /// <summary><c>throw HubErrorCode.WrongPhase.ToHubException();</c></summary>
    public static HubException ToHubException(this HubErrorCode code) => new(code.WireName());
}
