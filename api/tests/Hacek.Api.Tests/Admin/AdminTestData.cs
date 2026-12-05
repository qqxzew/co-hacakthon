using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Json;
using Hacek.Api.Tests.Contract;

namespace Hacek.Api.Tests.Admin;

internal static class AdminTestData
{
    public static readonly string RepoRoot = Path.GetFullPath(Path.Combine(Fixtures.Dir, "..", ".."));

    public static readonly IReadOnlySet<string> Brands = LoadBrands();

    public static JsonObject Node(string fixture) => (JsonObject)Fixtures.Load(fixture);

    public static T Read<T>(JsonNode node) => node.Deserialize<T>(HacekJson.Options)!;

    public static ScenarioInput ScenarioInput() => Read<ScenarioInput>(Node("admin-scenario-input.json"));
    public static ArticleInput ArticleInput() => Read<ArticleInput>(Node("admin-article-input.json"));

    public static Stat Stat(string id = "test-stat") => new()
    {
        Id = id, Value = "42 %", Label = "dětí dostalo podvodnou zprávu", SourceUrl = "https://policie.gov.cz/x",
    };

    private static IReadOnlySet<string> LoadBrands()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "content", "brands.json")));
        return doc.RootElement.GetProperty("brands").EnumerateArray()
            .Select(b => b.GetProperty("name").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
