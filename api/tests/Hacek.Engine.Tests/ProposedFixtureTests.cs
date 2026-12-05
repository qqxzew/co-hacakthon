using System.Text.Json.Nodes;
using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

/// <summary>engine/tests/fixtures/engine-golden-proposed.json: cases proposed for the contract fixture (warm-up vs
/// no-3×, rule policy, mainTrick). The managed engine is the source of truth, so it must pass them; the Rust crate runs
/// the same file (engine/tests/golden.rs).</summary>
internal static class ProposedFixture
{
    public static JsonObject Load()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "engine", "tests", "fixtures", "engine-golden-proposed.json");
            if (File.Exists(path))
                return JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        }
        throw new FileNotFoundException($"No engine/tests/fixtures/engine-golden-proposed.json above {AppContext.BaseDirectory}.");
    }

    /// <summary>A rulePicks case: arms from alpha/beta/touched (Events 1/0) and lastPicks; class mean null → no class.</summary>
    public static (PlayerArms Arms, ClassStats Class) RuleCase(JsonNode c)
    {
        var arms = new PlayerArms
        {
            Alpha = Fixtures.Doubles(c["alpha"]),
            Beta = Fixtures.Doubles(c["beta"]),
            Events = [.. Fixtures.Bools(c["touched"]).Select(t => t ? 1 : 0)],
            LastPicks = Fixtures.Arms(c["lastPicks"]),
        };
        return (arms, ClassOf(c));
    }

    /// <summary>A mainArms case: arms from alpha/beta/events; class mean null → neutral 0.5.</summary>
    public static (PlayerArms Arms, ClassStats Class) MainArmCase(JsonNode c)
    {
        var arms = new PlayerArms
        {
            Alpha = Fixtures.Doubles(c["alpha"]),
            Beta = Fixtures.Doubles(c["beta"]),
            Events = [.. c["events"]!.AsArray().Select(n => n!.GetValue<int>())],
        };
        return (arms, ClassOf(c));
    }

    public static Arm? Expected(JsonNode c) =>
        c["expected"] is { } e ? Fixtures.ArmOf(e.GetValue<string>()) : null;

    private static ClassStats ClassOf(JsonNode c) => c["classMean"] is JsonArray m
        ? new ClassStats(Fixtures.Doubles(m), PlayerArms.Fresh(EngineConfig.Default), 10)
        : ClassStats.Neutral(EngineConfig.Default);
}

public sealed class ProposedFixtureTests
{
    private static readonly JsonObject Proposed = ProposedFixture.Load();

    [Fact]
    public void Thompson_policy_passes_the_proposed_picks()
    {
        foreach (var c in Proposed["picks"]!.AsArray())
        {
            var index = new ThompsonPolicy().Pick(Fixtures.Touched(Fixtures.Bools(c!["touched"])),
                Fixtures.Doubles(c["theta"]), new PickContext(Fixtures.Arms(c["lastPicks"])));
            Assert.Equal(Fixtures.ArmOf(c["expected"]!.GetValue<string>()), (Arm)index);
        }
    }

    [Fact]
    public void Rule_engine_passes_the_proposed_rule_picks()
    {
        var engine = ManagedEngine.Create("rule");
        foreach (var c in Proposed["rulePicks"]!.AsArray())
        {
            var (arms, cls) = ProposedFixture.RuleCase(c!);
            Assert.Equal(Fixtures.ArmOf(c!["expected"]!.GetValue<string>()), engine.Pick(arms, cls, new SplitMixSource(0)));
        }
    }

    [Fact]
    public void Managed_engine_passes_the_proposed_main_arms()
    {
        var engine = ManagedEngine.Create("thompson");
        var cases = Proposed["mainArms"]!.AsArray();
        Assert.NotEmpty(cases);
        foreach (var c in cases)
        {
            var (arms, cls) = ProposedFixture.MainArmCase(c!);
            Assert.Equal(ProposedFixture.Expected(c!), engine.MainArm(arms, cls));
        }
    }
}
