namespace Hacek.Api.Features.Game.Domain;

/// <summary>A rule violation inside a room. The hub turns it into <c>Code.ToHubException()</c>; REST endpoints
/// map it to a Problem. The message is the enum name only (no player data).</summary>
public sealed class GameException(HubErrorCode code) : Exception(code.ToString())
{
    public HubErrorCode Code { get; } = code;
}

public static class Guard
{
    /// <summary><c>Guard.Ensure(round is not null, HubErrorCode.RoundOver);</c></summary>
    public static void Ensure(bool condition, HubErrorCode code)
    {
        if (!condition)
            throw new GameException(code);
    }

    public static GameException Fail(HubErrorCode code) => new(code);
}
