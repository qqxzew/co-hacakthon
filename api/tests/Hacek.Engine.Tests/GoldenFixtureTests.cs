using System.Text.Json.Nodes;
using Hacek.Engine.Policies;

namespace Hacek.Engine.Tests;

/// <summary>contracts/fixtures/engine-golden.json: the shared fixture both the managed and the Rust engine must pass.</summary>
public sealed class GoldenFixtureTests
{
    private static readonly JsonObject Golden = Fixtures.Golden();

    [Fact]
    public void Arm_order_matches_the_fixture()
    {
        var names = Golden["armOrder"]!.AsArray().Select(a => a!.GetValue<string>()).ToArray();
        Assert.Equal(Fixtures.ArmNames, names);
        Assert.Equal(EngineConstants.ArmCount, Enum.GetValues<Arm>().Length);
        for (var i = 0; i < names.Length; i++)
            Assert.Equal(names[i], JsonNamingPolicyCamel(((Arm)i).ToString()));
    }

    [Fact]
    public void Outcome_values_match_the_fixture()
    {
        foreach (var (name, node) in Golden["outcomeValue"]!.AsObject())
        {
            double? expected = node is null ? null : node.GetValue<double>();
            Assert.Equal(expected, EngineConstants.Value(Fixtures.OutcomeOf(name)));
        }
    }

    [Fact]
    public void Updates_match_the_fixture()
    {
        var updates = Golden["updates"]!.AsObject();
        var start = updates["start"]!.AsObject();
        var config = new EngineConfig
        {
            PriorAlpha = start["alpha"]!.GetValue<double>(),
            PriorBeta = start["beta"]!.GetValue<double>(),
        };
        var engine = ManagedEngine.Create("thompson", config);
        var arms = PlayerArms.Fresh(config);

        foreach (var step in updates["steps"]!.AsArray())
        {
            engine.Update(arms,
                Fixtures.ArmOf(step!["arm"]!.GetValue<string>()),
                Fixtures.OutcomeOf(step["outcome"]!.GetValue<string>()),
                step["weight"]!.GetValue<double>());
        }

        foreach (var (name, node) in updates["expected"]!.AsObject())
        {
            var i = (int)Fixtures.ArmOf(name);
            Assert.Equal(node!["alpha"]!.GetValue<double>(), arms.Alpha[i], 12);
            Assert.Equal(node["beta"]!.GetValue<double>(), arms.Beta[i], 12);
            Assert.Equal(node["touched"]!.GetValue<bool>(), arms.IsTouched((Arm)i));
        }
    }

    public static TheoryData<string> PickNames() =>
        [.. Fixtures.Golden()["picks"]!.AsArray().Select(p => p!["name"]!.GetValue<string>())];

    [Theory]
    [MemberData(nameof(PickNames))]
    public void Thompson_policy_matches_the_fixture_picks(string name)
    {
        var (arms, theta, lastPicks, expected) = PickCase(name);

        var index = new ThompsonPolicy().Pick(arms, theta, new PickContext(lastPicks));

        Assert.Equal(expected, (Arm)index);
    }

    [Theory]
    [MemberData(nameof(PickNames))]
    public void Managed_engine_matches_the_fixture_picks_and_records_the_pick(string name)
    {
        var (arms, theta, lastPicks, expected) = PickCase(name);
        arms.LastPicks = [.. lastPicks];
        var sampler = new FixedThetaSampler(theta);
        var engine = new ManagedEngine(new ThompsonPolicy(), sampler, EngineConfig.Default);

        var picked = engine.Pick(arms, ClassStats.Neutral(EngineConfig.Default), new SplitMixSource(1));

        Assert.Equal(expected, picked);
        Assert.Equal(1, sampler.Calls); // θ is sampled for all arms even during warm-up
        Assert.Same(arms, sampler.LastArms);
        Assert.Equal(expected, arms.LastPicks[^1]);
        Assert.True(arms.LastPicks.Count <= EngineConstants.MaxSameArmInRow);
    }

    /// <summary>Optional key proposed by the Rust crate (engine/tests/fixtures/engine-golden-proposed.json); runs once
    /// the contract fixture carries it.</summary>
    [Fact]
    public void Rule_policy_matches_the_fixture_rule_picks_when_present()
    {
        if (Golden["rulePicks"] is not JsonArray cases)
            return;

        foreach (var c in cases)
        {
            var arms = new PlayerArms
            {
                Alpha = Fixtures.Doubles(c!["alpha"]),
                Beta = Fixtures.Doubles(c["beta"]),
                Events = [.. Fixtures.Bools(c["touched"]).Select(t => t ? 1 : 0)],
            };
            ClassStats? cls = c["classMean"] is JsonArray m
                ? new ClassStats(Fixtures.Doubles(m), PlayerArms.Fresh(EngineConfig.Default), 1)
                : null;

            var index = new RulePolicy().Pick(arms, new double[EngineConstants.ArmCount],
                new PickContext(Fixtures.Arms(c["lastPicks"]), cls));

            Assert.Equal(Fixtures.ArmOf(c["expected"]!.GetValue<string>()), (Arm)index);
        }
    }

    private static (PlayerArms Arms, double[] Theta, List<Arm> LastPicks, Arm Expected) PickCase(string name)
    {
        var c = Golden["picks"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;
        return (Fixtures.Touched(Fixtures.Bools(c["touched"])),
            Fixtures.Doubles(c["theta"]),
            Fixtures.Arms(c["lastPicks"]),
            Fixtures.ArmOf(c["expected"]!.GetValue<string>()));
    }

    private static string JsonNamingPolicyCamel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
