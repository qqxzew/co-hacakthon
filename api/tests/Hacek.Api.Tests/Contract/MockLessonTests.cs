using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Contract;

/// <summary>
/// mock-lesson.json: every timeline payload is a valid payload of its event (for each receiving side)
/// and every response is a valid result of its hub method, and both round-trip unchanged. Relative times ("+N", "-N") are made
/// absolute first: lesson start 09:05:00.000Z + atMs ± N.
/// </summary>
public sealed partial class MockLessonTests
{
    private static readonly DateTimeOffset LessonStart = Iso.Parse("2026-12-05T09:05:00.000Z");

    [GeneratedRegex(@"^[+-]\d+$")]
    private static partial Regex RelativeTime();

    private static readonly JsonObject Lesson = Assert.IsType<JsonObject>(Fixtures.Load("mock-lesson.json"));

    [Fact]
    public void Has_only_the_documented_top_level_keys() =>
        Assert.Equal(["comment", "responses", "timeline"], Lesson.Select(p => p.Key).Order());

    [Fact]
    public void Timeline_payloads_match_their_event_types()
    {
        var timeline = Assert.IsType<JsonArray>(Lesson["timeline"]);
        Assert.NotEmpty(timeline);
        var failures = new List<string>();
        var lastAtMs = 0L;

        for (var i = 0; i < timeline.Count; i++)
        {
            var entry = Assert.IsType<JsonObject>(timeline[i]);
            var where = $"timeline[{i}]";
            var keys = entry.Select(p => p.Key).Order().ToList();
            if (!keys.SequenceEqual(["atMs", "event", "payload", "to"]))
            {
                failures.Add($"{where}: keys {string.Join(",", keys)}");
                continue;
            }

            var atMs = entry["atMs"]!.GetValue<long>();
            var name = entry["event"]!.GetValue<string>();
            var to = entry["to"]!.GetValue<string>();
            where = $"timeline[{i}] {name} @{atMs} to {to}";
            if (atMs < lastAtMs)
                failures.Add($"{where}: atMs goes backwards");
            lastAtMs = atMs;

            Type[] sides = to switch
            {
                "host" => [typeof(IHostClient)],
                "player" => [typeof(IPlayerClient)],
                "both" => [typeof(IHostClient), typeof(IPlayerClient)],
                _ => [],
            };
            if (sides.Length == 0)
                failures.Add($"{where}: unknown 'to'");

            var payload = Absolutize(entry["payload"], LessonStart.AddMilliseconds(atMs), where, failures);
            foreach (var side in sides)
                CheckEvent(side, name, payload, where, failures);
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Responses_match_their_hub_method_results()
    {
        var responses = Assert.IsType<JsonObject>(Lesson["responses"]);
        var failures = new List<string>();

        foreach (var (key, value) in responses)
        {
            var name = key.Split('.')[0];
            var method = typeof(IPlayerHub).GetMethod(name) ?? typeof(IHostHub).GetMethod(name);
            if (method is null)
            {
                failures.Add($"responses.{key}: '{name}' is not a PlayerHub/HostHub method");
                continue;
            }
            if (!method.ReturnType.IsGenericType)
            {
                failures.Add($"responses.{key}: {name} returns void and must have no entry");
                continue;
            }

            var resultType = method.ReturnType.GetGenericArguments()[0];
            var payload = Absolutize(value, LessonStart, $"responses.{key}", failures);
            IEnumerable<JsonNode?> results = payload is JsonArray successive ? successive : [payload];
            foreach (var result in results)
                TryDeserialize(result, resultType, $"responses.{key}", failures);
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static void CheckEvent(Type side, string name, JsonNode? payload, string where, List<string> failures)
    {
        var method = side.GetMethod(name);
        var sideName = side == typeof(IHostClient) ? "HostEvents" : "PlayerEvents";
        if (method is null)
        {
            failures.Add($"{where}: '{name}' is not in {sideName}");
            return;
        }

        var parameters = method.GetParameters();
        if (parameters.Length == 0)
        {
            if (payload is not null)
                failures.Add($"{where}: {sideName}.{name} has no payload, expected null");
            return;
        }

        TryDeserialize(payload, parameters[0].ParameterType, $"{where} ({sideName})", failures);
    }

    /// <summary>Deserializes and serializes back, like ContractTests: a key that changes or disappears
    /// (e.g. an explicit null on a <c>field?: T</c> key, which the contract forbids) is a failure.</summary>
    private static void TryDeserialize(JsonNode? json, Type type, string where, List<string> failures)
    {
        object? value;
        try
        {
            value = json is null ? null : JsonSerializer.Deserialize(json, type, HacekJson.Options);
        }
        catch (JsonException ex)
        {
            failures.Add($"{where}: not a {type.Name}: {ex.Message}");
            return;
        }

        if (value is null)
        {
            failures.Add($"{where}: null is not a {type.Name}");
            return;
        }

        var diffs = JsonDiff.Compare(json, JsonSerializer.SerializeToNode(value, type, HacekJson.Options));
        if (diffs.Count > 0)
            failures.Add($"{where}: {type.Name} changed in the round-trip: {string.Join("; ", diffs)}");
    }

    /// <summary>Copy of <paramref name="node"/> with every relative time replaced by an absolute Iso string.</summary>
    private static JsonNode? Absolutize(JsonNode? node, DateTimeOffset anchor, string where, List<string> failures)
    {
        switch (node)
        {
            case JsonObject obj:
                return new JsonObject(obj.Select(p => KeyValuePair.Create(p.Key, Absolutize(p.Value, anchor, where, failures))));
            case JsonArray array:
                return new JsonArray([.. array.Select(item => Absolutize(item, anchor, where, failures))]);
            case JsonValue value when value.TryGetValue<string>(out var text):
                if (RelativeTime().IsMatch(text))
                    return JsonValue.Create(Iso.Format(anchor.AddMilliseconds(long.Parse(text, System.Globalization.CultureInfo.InvariantCulture))));
                if (Iso.TryParse(text, out _))
                    failures.Add($"{where}: absolute time '{text}' (mock-lesson.json uses relative times only)");
                return JsonValue.Create(text);
            default:
                return node?.DeepClone();
        }
    }
}
