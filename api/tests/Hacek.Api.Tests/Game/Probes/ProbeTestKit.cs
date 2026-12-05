using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Tests.Infrastructure;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Probes;

/// <summary>Probe-slice helpers: a quiz-phase state, the repo brands.json as content, a context with a fake engine.</summary>
internal static class ProbeTestKit
{
    public static readonly DateTimeOffset QuizStart = TestKit.LessonStart.AddMinutes(2);

    private static readonly Lazy<IReadOnlyList<BrandDef>> RepoBrands = new(LoadBrands);

    public static IReadOnlyList<BrandDef> Brands => RepoBrands.Value;

    /// <summary>Content with the real brands.json and two default skins.</summary>
    public static ContentSnapshot Content() => new()
    {
        Scenarios = [],
        Brands = Brands,
        Avatars = new AvatarCatalog(
            [new AvatarEntry("default-1", "Modrý", true), new AvatarEntry("default-2", "Zelený", true), new AvatarEntry("neon", "Neon", false)],
            [], []),
        Stats = [],
        Articles = [],
        News = [],
        Faq = [],
        Source = "test",
        LoadedAt = TestKit.LessonStart,
    };

    /// <summary>A room in the quiz, Step Results (probe window open), every player due for a probe.</summary>
    public static RoomState QuizState(int players, bool traps = true, bool teacher = false, ulong seed = 42)
    {
        var state = TestKit.NewState(players, traps, seed: seed, teacher: teacher);
        state.Phase = Phase.Quiz;
        state.Quiz.StartedAt = QuizStart;
        state.Quiz.Step = QuizStep.Results;
        foreach (var p in state.Players)
            p.NextProbeAt = QuizStart;
        return state;
    }

    public static RoomContext Ctx(RoomState state, DateTimeOffset now, TestEngine engine, RecordingRoomOutput output,
        GameOptions? options = null) =>
        TestKit.Context(state, now, engine, Content(), output, options ?? TestKit.FastOptions());

    public static TestEngine Engine(Arm? pick = null) => new() { NextPick = pick };

    public static IReadOnlyList<Probe> ProbesSent(RecordingRoomOutput output, string? playerId = null) =>
        [.. output.Log.Where(s => s.Name == "Probe" && (playerId is null || s.Key == playerId)).Select(s => (Probe)s.Payload!)];

    public static int CountDiffs(string a, string b)
    {
        Assert.Equal(a.Length, b.Length);
        var diffs = 0;
        for (var i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                diffs++;
        return diffs;
    }

    private static IReadOnlyList<BrandDef> LoadBrands()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "content", "brands.json")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir!.FullName, "content", "brands.json")));
        return
        [
            .. doc.RootElement.GetProperty("brands").EnumerateArray().Select(b => new BrandDef(
                b.GetProperty("id").GetString()!,
                b.GetProperty("name").GetString()!,
                b.GetProperty("parodyOf").GetString()!,
                b.GetProperty("domain").GetString()!,
                [.. b.GetProperty("fakeDomains").EnumerateArray().Select(d => d.GetString()!)])),
        ];
    }
}
