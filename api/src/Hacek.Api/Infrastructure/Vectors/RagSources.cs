using System.Text;
using System.Text.Json;

namespace Hacek.Api.Infrastructure.Vectors;

public static class RagSourceKinds
{
    public const string Article = "article";
    public const string Research = "research";
}

/// <summary>A whole source document before chunking. <see cref="Source"/> is the article slug or "research".</summary>
public sealed record RagDocument(string Source, string SourceKind, string Title, string Text);

/// <summary>Where RAG documents come from. The default (<see cref="DbRagDocumentSource"/>) reads approved
/// articles from Postgres with the seed files as fallback; another implementation can replace it via DI.</summary>
public interface IRagDocumentSource
{
    Task<IReadOnlyList<RagDocument>> LoadAsync(CancellationToken ct);
}

/// <summary>
/// Reads approved articles from <c>{Content:Path}/articles/*.json</c> and the scam research from
/// <c>{Content:Path}/research.md</c> (the api image copies docs/research.md there). When Content:Path is not
/// set, the repo's <c>content/</c> and <c>docs/research.md</c> are found by walking up from the content root.
/// Only our own content: never user input.
/// </summary>
public sealed class FileRagDocumentSource(IConfiguration configuration, IHostEnvironment env, ILogger<FileRagDocumentSource> logger)
    : IRagDocumentSource
{
    public async Task<IReadOnlyList<RagDocument>> LoadAsync(CancellationToken ct)
    {
        var docs = new List<RagDocument>();
        var contentDir = ResolveContentDir();

        if (contentDir is not null && Directory.Exists(Path.Combine(contentDir, "articles")))
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(contentDir, "articles"), "*.json").Order(StringComparer.Ordinal))
            {
                try
                {
                    var json = await File.ReadAllTextAsync(file, ct);
                    docs.AddRange(ParseArticles(json));
                }
                catch (Exception ex) when (ex is JsonException or IOException)
                {
                    logger.LogWarning("RAG: skipped article file {File} ({ErrorType})", Path.GetFileName(file), ex.GetType().Name);
                }
            }
        }

        var research = ResolveResearch(contentDir);
        if (research is not null)
            docs.Add(new RagDocument("research", RagSourceKinds.Research, "Vzorce podvodů (research)", await File.ReadAllTextAsync(research, ct)));

        logger.LogInformation("RAG: loaded {Articles} articles, research {Research}",
            docs.Count(d => d.SourceKind == RagSourceKinds.Article), research is null ? "missing" : "found");
        return docs;
    }

    private string? ResolveContentDir()
    {
        var configured = configuration["Content:Path"];
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured, env.ContentRootPath);
        return FindUp(env.ContentRootPath, "content", Directory.Exists);
    }

    private string? ResolveResearch(string? contentDir)
    {
        if (contentDir is not null && File.Exists(Path.Combine(contentDir, "research.md")))
            return Path.Combine(contentDir, "research.md");
        return FindUp(env.ContentRootPath, Path.Combine("docs", "research.md"), File.Exists);
    }

    private static string? FindUp(string start, string relative, Func<string, bool> exists)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (exists(candidate))
                return candidate;
        }
        return null;
    }

    /// <summary>One article object or an array of them (contract ArticleRecord/ArticleInput). Articles with
    /// <c>approved: false</c> are skipped; a missing flag counts as approved (seed files list only approved ones).</summary>
    public static IEnumerable<RagDocument> ParseArticles(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement.EnumerateArray().ToList()
            : [doc.RootElement];
        var result = new List<RagDocument>();
        foreach (var a in items)
        {
            if (a.ValueKind != JsonValueKind.Object || Str(a, "slug") is not { Length: > 0 } slug)
                continue;
            if (a.TryGetProperty("approved", out var approved) && approved.ValueKind == JsonValueKind.False)
                continue;
            var title = Str(a, "title") ?? slug;
            var example = a.TryGetProperty("example", out var ex) ? ScenarioText(ex) : "";
            var realCase = a.TryGetProperty("realCase", out var rc) && rc.ValueKind == JsonValueKind.Object ? Str(rc, "text") : null;
            result.Add(new RagDocument(slug, RagSourceKinds.Article, title,
                ArticleText(title, Str(a, "lead"), example, StrList(a, "whyItWorks"), StrList(a, "whatToDo"), realCase)));
        }
        return result;
    }

    /// <summary>The text RAG indexes for one article (same layout for seed files and DB rows).</summary>
    public static string ArticleText(string title, string? lead, string example, IReadOnlyList<string> whyItWorks,
        IReadOnlyList<string> whatToDo, string? realCase)
    {
        var sb = new StringBuilder();
        sb.Append(title).Append('\n');
        if (!string.IsNullOrWhiteSpace(lead)) sb.Append(lead).Append('\n');
        if (example.Length > 0) sb.Append("Příklad zprávy: ").Append(example).Append('\n');
        AppendList(sb, whyItWorks, "Proč to funguje:");
        AppendList(sb, whatToDo, "Co dělat:");
        if (!string.IsNullOrWhiteSpace(realCase))
            sb.Append("Skutečný případ: ").Append(realCase).Append('\n');
        return sb.ToString().Trim();
    }

    /// <summary>All zone texts of a contract Scenario (the article example), joined.</summary>
    public static string ScenarioText(JsonElement scenario)
    {
        if (scenario.ValueKind != JsonValueKind.Object
            || !scenario.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return "";
        var texts = new List<string>();
        foreach (var item in items.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                foreach (var part in parts.EnumerateArray())
                    if (part.ValueKind == JsonValueKind.Object && Str(part, "text") is { } t)
                        texts.Add(t);
        return string.Join(" ", texts);
    }

    private static void AppendList(StringBuilder sb, IReadOnlyList<string> items, string heading)
    {
        if (items.Count == 0)
            return;
        sb.Append(heading).Append('\n');
        foreach (var item in items)
            sb.Append("- ").Append(item).Append('\n');
    }

    private static List<string> StrList(JsonElement a, string name) =>
        a.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Select(i => i.GetString()!)]
            : [];

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
