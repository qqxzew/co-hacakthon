using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game;

/// <summary>Builders shared by every game slice's tests. Pure: no host, no Redis, no Postgres.</summary>
public static class TestKit
{
    public static readonly DateTimeOffset LessonStart = new(2026, 12, 5, 9, 5, 0, TimeSpan.Zero);

    /// <summary>Roster nicks (fixtures/README.md "Shared roster" style), then "Hráč N".</summary>
    public static readonly string[] Nicks =
    [
        "Lagující Krtek", "Mlžný Sumec", "Rychlý Tapír", "Turbo Jezevec", "Tichý Rys", "Hbitý Kapr",
        "Ospalá Sova", "Zmatený Lemur", "Bystrý Krtek", "Líný Sumec", "Divoký Tapír", "Veselý Jezevec",
    ];

    /// <summary>Short timings for tests (rounds of 10 s).</summary>
    public static GameOptions FastOptions() => new() { RoundSeconds = 10, DomainRoundSeconds = 4, VideoSeconds = 5, ShopSeconds = 5 };

    /// <summary>A lobby with <paramref name="players"/> players p1..pN (no teacher unless <paramref name="teacher"/>,
    /// then the last one is the teacher).</summary>
    public static RoomState NewState(int players = 0, bool traps = true, int quizMinutes = 10, ulong seed = 42,
        bool teacher = false, GameOptions? options = null)
    {
        var state = RoomStateFactory.New("K7M2QX", "host-token-for-tests-00", "teacher-token-for-test", new HostSettings(8, quizMinutes, traps, true),
            LessonStart, seed, options ?? new GameOptions());
        for (var i = 1; i <= players; i++)
        {
            var id = $"p{++state.Ids.Player}";
            var session = Guid.Parse($"00000000-0000-4000-8000-{i:D12}").ToString("D");
            state.Players.Add(new PlayerState
            {
                PlayerId = id,
                SessionId = session,
                Nick = i <= Nicks.Length ? Nicks[i - 1] : $"Hráč {i}",
                RerollsLeft = 3,
                JoinedAt = LessonStart,
                IsTeacher = teacher && i == players,
                Arms = PlayerArms.Fresh(EngineConfig.Default),
            });
            state.Sessions[session] = id;
        }
        return state;
    }

    public static ContentSnapshot EmptyContent() => new()
    {
        Scenarios = [],
        Brands = [],
        Avatars = new AvatarCatalog([new AvatarEntry("default-1", "Základní modrý", true)], [], []),
        Stats = [],
        Articles = [],
        News = [],
        Faq = [],
        Source = "test",
        LoadedAt = LessonStart,
    };

    /// <summary>A context as the Room would build it for one command.</summary>
    public static RoomContext Context(RoomState state, DateTimeOffset? now = null, IEngine? engine = null,
        ContentSnapshot? content = null, IRoomOutput? output = null, GameOptions? options = null) =>
        new(state, RoomClock.Truncate(now ?? LessonStart), new SeededRandom(state.Rng), content ?? EmptyContent(),
            output ?? new RecordingRoomOutput(), options ?? FastOptions(), engine ?? new TestEngine());
}
