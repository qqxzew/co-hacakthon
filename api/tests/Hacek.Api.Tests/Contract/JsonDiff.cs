using System.Text.Json.Nodes;

namespace Hacek.Api.Tests.Contract;

/// <summary>Readable, path-based differences between two JSON trees (object key order is ignored).</summary>
public static class JsonDiff
{
    public static IReadOnlyList<string> Compare(JsonNode? expected, JsonNode? actual)
    {
        var diffs = new List<string>();
        Walk("$", expected, actual, diffs);
        return diffs;
    }

    private static void Walk(string path, JsonNode? expected, JsonNode? actual, List<string> diffs)
    {
        switch (expected, actual)
        {
            case (JsonObject e, JsonObject a):
                foreach (var (key, value) in e)
                {
                    if (!a.TryGetPropertyValue(key, out var other))
                        diffs.Add($"{path}.{key}: missing after round-trip (was {Short(value)})");
                    else
                        Walk($"{path}.{key}", value, other, diffs);
                }
                foreach (var (key, value) in a)
                {
                    if (!e.ContainsKey(key))
                        diffs.Add($"{path}.{key}: added by round-trip ({Short(value)})");
                }
                break;

            case (JsonArray e, JsonArray a):
                if (e.Count != a.Count)
                    diffs.Add($"{path}: array length {e.Count} -> {a.Count}");
                for (var i = 0; i < Math.Min(e.Count, a.Count); i++)
                    Walk($"{path}[{i}]", e[i], a[i], diffs);
                break;

            default:
                if (!JsonNode.DeepEquals(expected, actual))
                    diffs.Add($"{path}: {Short(expected)} -> {Short(actual)}");
                break;
        }
    }

    private static string Short(JsonNode? node)
    {
        var text = node?.ToJsonString() ?? "null";
        return text.Length <= 80 ? text : text[..77] + "...";
    }
}
