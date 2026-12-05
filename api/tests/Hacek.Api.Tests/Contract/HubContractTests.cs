using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Contract;

/// <summary>Hub method/event names and hub-errors.json against the C# mirror of realtime.ts.</summary>
public sealed partial class HubContractTests
{
    private static readonly string RealtimeTs = File.ReadAllText(
        Path.Combine(Path.GetDirectoryName(Fixtures.Dir)!, "realtime.ts"));

    [GeneratedRegex(@"^\s*(?<name>[A-Z]\w*)\((?<params>[^)]*)\)\s*:", RegexOptions.Multiline)]
    private static partial Regex MethodLine();

    /// <summary>"Name(a,b)" per method of a realtime.ts interface; parameter names only (types are
    /// covered by the fixtures).</summary>
    private static List<string> TsSignatures(string interfaceName)
    {
        var header = $"export interface {interfaceName} {{\n";
        var start = RealtimeTs.IndexOf(header, StringComparison.Ordinal);
        Assert.True(start >= 0, $"realtime.ts has no multi-line 'export interface {interfaceName}'.");
        start += header.Length;
        var body = RealtimeTs[start..RealtimeTs.IndexOf("\n}", start, StringComparison.Ordinal)];
        return [.. MethodLine().Matches(body).Select(m =>
        {
            var names = m.Groups["params"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => p.Split(':')[0].Trim());
            return $"{m.Groups["name"].Value}({string.Join(",", names)})";
        }).Order(StringComparer.Ordinal)];
    }

    private static List<string> CsSignatures(Type type) =>
        [.. type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => $"{m.Name}({string.Join(",", m.GetParameters().Select(p => p.Name))})")
            .Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("PlayerHub", typeof(IPlayerHub))]
    [InlineData("HostHub", typeof(IHostHub))]
    [InlineData("HostEvents", typeof(IHostClient))]
    [InlineData("PlayerEvents", typeof(IPlayerClient))]
    public void Interfaces_match_realtime_ts_names_and_parameters(string tsInterface, Type csInterface)
    {
        var ts = TsSignatures(tsInterface);
        Assert.NotEmpty(ts);
        Assert.Equal(ts, CsSignatures(csInterface));
    }

    private static IEnumerable<string> MethodNames(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Select(m => m.Name);

    [Fact]
    public void Name_lists_match_the_interfaces()
    {
        Assert.Equal(MethodNames(typeof(IPlayerHub)).Order(), HubMethods.Player.Order());
        Assert.Equal(MethodNames(typeof(IHostHub)).Order(), HubMethods.Host.Order());
        Assert.Equal(MethodNames(typeof(IHostClient)).Order(), HubEvents.Host.Order());
        Assert.Equal(MethodNames(typeof(IPlayerClient)).Order(), HubEvents.Player.Order());
        Assert.Empty(HubMethods.Player.Intersect(HubMethods.Host));
    }

    [Fact]
    public void Hub_errors_lists_exactly_the_hub_methods_with_valid_codes_in_declaration_order()
    {
        var root = Assert.IsType<JsonObject>(Fixtures.Load("hub-errors.json"));
        Assert.Equal(["comment", "methods"], root.Select(p => p.Key).Order());

        var methods = Assert.IsType<JsonObject>(root["methods"]);
        var expected = HubMethods.Player.Concat(HubMethods.Host).Order().ToList();
        Assert.Equal(expected, methods.Select(p => p.Key).Order().ToList());

        foreach (var (method, node) in methods)
        {
            List<HubErrorCode> codes;
            try
            {
                codes = node.Deserialize<List<HubErrorCode>>(HacekJson.Options)!;
            }
            catch (JsonException ex)
            {
                Assert.Fail($"hub-errors.json {method}: not a list of HubErrorCode ({ex.Message})");
                return;
            }

            Assert.True(codes.Distinct().Count() == codes.Count, $"{method}: duplicate codes");
            Assert.True(codes.SequenceEqual(codes.Order()), $"{method}: codes not in HubErrorCode declaration order");
        }
    }
}
