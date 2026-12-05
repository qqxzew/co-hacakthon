namespace Hacek.Api.Features.Game.Domain;

public static class RoomStateFactory
{
    /// <summary>A fresh lobby. Raw tokens are hashed here and never stored.</summary>
    public static RoomState New(
        string code, string hostToken, string teacherToken, HostSettings settings,
        DateTimeOffset now, ulong seed, GameOptions options)
    {
        now = RoomClock.Truncate(now);
        return new RoomState
        {
            Code = code,
            HostTokenHash = RoomTokens.Hash(hostToken),
            TeacherTokenHash = RoomTokens.Hash(teacherToken),
            Settings = settings,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(options.RoomTtlMinutes),
            Phase = Phase.Lobby,
            Rng = new RngState { Seed = seed },
        };
    }
}
