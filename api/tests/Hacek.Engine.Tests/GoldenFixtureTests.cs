using System.Text.Json.Nodes;

namespace Hacek.Engine.Tests;

/// <summary>Smoke test until the managed policy lands (build step 5): the shared golden fixture that
/// both the managed and the Rust engine must pass is present and uses the six contract arms.</summary>
public sealed class GoldenFixtureTests
{
    private static string FindFixture()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "contracts", "fixtures", "engine-golden.json");
            if (File.Exists(path))
                return path;
        }
        throw new FileNotFoundException($"No contracts/fixtures/engine-golden.json above {AppContext.BaseDirectory}.");
    }

    [Fact]
    public void Golden_fixture_lists_the_six_arms_in_contract_order()
    {
        var golden = JsonNode.Parse(File.ReadAllText(FindFixture()))!.AsObject();

        var arms = golden["armOrder"]!.AsArray().Select(a => a!.GetValue<string>());
        Assert.Equal(["urgency", "reward", "authority", "lossFear", "friend", "crowd"], arms);
        Assert.NotNull(golden["updates"]);
    }
}
