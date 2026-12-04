using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Check;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Reports;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Http;

namespace Hacek.Api.Tests.Contract;

/// <summary>Locates and loads contracts/fixtures, and maps file names to C# types (fixtures/README.md).</summary>
public static class Fixtures
{
    public static readonly string Dir = Path.Combine(FindRepoRoot(), "contracts", "fixtures");

    /// <summary>Files that are not one value of one type (README "Special files").</summary>
    public static readonly IReadOnlySet<string> Special =
        new HashSet<string> { "mock-lesson.json", "engine-golden.json", "hub-errors.json" };

    /// <summary>File-name pattern → type, most specific first; the first match wins.</summary>
    private static readonly (string Pattern, Type Type)[] Map =
    [
        // Realtime (realtime.ts)
        ("scenario-*.json", typeof(Scenario)),
        ("round-started-player*.json", typeof(RoundStartedPlayer)),
        ("round-started-host*.json", typeof(RoundStartedHost)),
        ("round-ended-player*.json", typeof(RoundEndedPlayer)),
        ("round-ended-host*.json", typeof(RoundEndedHost)),
        ("probe-*.json", typeof(Probe)),
        ("answers.json", typeof(List<Answer>)),
        ("chest-items.json", typeof(List<ChestItem>)),
        ("avatar-choices.json", typeof(List<AvatarChoice>)),
        ("leaderboard*.json", typeof(Leaderboard)),
        ("inventory.json", typeof(Inventory)),
        ("join-request*.json", typeof(JoinRequest)),
        ("join-result*.json", typeof(JoinResult)),
        ("host-state*.json", typeof(HostState)),
        ("ask-request.json", typeof(AskRequest)),
        ("ask-resolved*.json", typeof(AskResolved)),
        ("phase-changed-*.json", typeof(PhaseChanged)),
        ("reveal-host*.json", typeof(RevealHost)),
        ("reveal-player*.json", typeof(RevealPlayer)),

        // REST (openapi.yaml)
        ("create-room.json", typeof(CreateRoom)),
        ("room-created.json", typeof(RoomCreated)),
        ("room-info.json", typeof(RoomInfo)),
        ("report*.json", typeof(Report)),
        ("article-summary.json", typeof(ArticleSummary)),
        ("article.json", typeof(Article)),
        ("stat.json", typeof(Stat)),
        ("check-result*.json", typeof(CheckResult)),
        ("check-ask-request.json", typeof(CheckAskRequest)),
        ("check-ask-chunk*.json", typeof(CheckAskChunk)),
        ("problem-*.json", typeof(Problem)),
        ("admin-scenario-input.json", typeof(ScenarioInput)),
        ("admin-scenario*.json", typeof(ScenarioRecord)),
        ("admin-article-input.json", typeof(ArticleInput)),
        ("admin-article.json", typeof(ArticleRecord)),
        ("admin-stat.json", typeof(StatRecord)),
        ("news-items.json", typeof(List<Hacek.Api.Features.News.NewsItem>)),
        ("faq-items.json", typeof(List<Hacek.Api.Features.Faq.FaqItem>)),
    ];

    public static IEnumerable<string> AllFiles() =>
        Directory.EnumerateFiles(Dir, "*.json").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal);

    public static Type? TypeFor(string fileName) =>
        Map.FirstOrDefault(m => Glob(m.Pattern).IsMatch(fileName)).Type;

    /// <summary>Parses a fixture and replaces every {"$ref": "file.json"} with that file's (resolved) content.</summary>
    public static JsonNode Load(string fileName) =>
        Resolve(Parse(fileName), [fileName]) ?? throw new InvalidDataException($"{fileName} is JSON null.");

    private static JsonNode? Parse(string fileName) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Dir, fileName)));

    /// <summary>Returns a detached copy of <paramref name="node"/> with every $ref replaced.</summary>
    private static JsonNode? Resolve(JsonNode? node, IReadOnlyList<string> chain) => node switch
    {
        JsonObject obj when obj.Count == 1 && obj["$ref"] is JsonValue refValue =>
            ResolveRef(refValue.GetValue<string>(), chain),
        JsonObject obj => new JsonObject(obj.Select(p => KeyValuePair.Create(p.Key, Resolve(p.Value, chain)))),
        JsonArray array => new JsonArray([.. array.Select(item => Resolve(item, chain))]),
        _ => node?.DeepClone(),
    };

    private static JsonNode? ResolveRef(string target, IReadOnlyList<string> chain) =>
        chain.Contains(target)
            ? throw new InvalidDataException($"$ref cycle: {string.Join(" -> ", chain)} -> {target}")
            : Resolve(Parse(target), [.. chain, target]);

    private static Regex Glob(string pattern) =>
        new("^" + Regex.Escape(pattern).Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant);

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "contracts", "fixtures")))
                return dir.FullName;
        }
        throw new DirectoryNotFoundException($"No contracts/fixtures above {AppContext.BaseDirectory}.");
    }

    public static string Pretty(JsonNode? node) =>
        node?.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) ?? "null";
}
