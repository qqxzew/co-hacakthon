using Hacek.Api.Infrastructure.Content;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>
/// Everything a slice module needs while the room handles ONE command. Created by the Room loop per command;
/// never stored. Modules (Rounds, Scoring, Probes, Reveal) mutate <see cref="State"/> and emit through
/// <see cref="Out"/>; they never read the wall clock (use <see cref="Now"/>) and never use another RNG.
/// </summary>
public sealed class RoomContext(
    RoomState state,
    DateTimeOffset now,
    IRandom rng,
    ContentSnapshot content,
    IRoomOutput output,
    GameOptions options,
    IEngine engine)
{
    public RoomState State { get; } = state;

    /// <summary>The clock at the start of this command, truncated to ms (<see cref="RoomClock.Truncate"/>).</summary>
    public DateTimeOffset Now { get; } = now;

    public IRandom Rng { get; } = rng;
    public ContentSnapshot Content { get; } = content;
    public IRoomOutput Out { get; } = output;
    public GameOptions Options { get; } = options;
    public IEngine Engine { get; } = engine;

    /// <summary>Set by a handler to shut the room down after this command (no snapshot, keys deleted).</summary>
    public bool CloseRequested { get; set; }

    /// <summary>Set together with <see cref="CloseRequested"/> by EndLesson: the class-aggregate report kept by
    /// the registry for a short while after the room (and all player data) is gone.</summary>
    public Reports.Report? ClosingReport { get; set; }

    /// <summary>The player, or GameException(Invalid).</summary>
    public PlayerState Player(string playerId) =>
        State.FindPlayer(playerId) ?? throw Guard.Fail(HubErrorCode.Invalid);

    /// <summary>Class aggregates for the engine (teacher excluded).</summary>
    public ClassStats ClassStats() => Engine.Class([.. State.Students().Select(p => p.Arms)]);

    public string NewPlayerId() => $"p{++State.Ids.Player}";
    public string NewRoundId() => $"r{++State.Ids.Round}";
    public string NewProbeId() => $"pr{++State.Ids.Probe}";
    public string NewAskId() => $"a{++State.Ids.Ask}";
    public string NewChestId() => $"c{++State.Ids.Chest}";
}

public static class RoomClock
{
    /// <summary>Drops sub-millisecond ticks so state times survive the Iso round trip unchanged.</summary>
    public static DateTimeOffset Truncate(DateTimeOffset t) => t.AddTicks(-(t.Ticks % TimeSpan.TicksPerMillisecond));
}
