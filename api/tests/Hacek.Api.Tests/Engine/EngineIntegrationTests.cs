using System.Text.Json;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Engine;
using Hacek.Api.Infrastructure.Json;
using Hacek.Engine;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hacek.Api.Tests.EngineSlice;

public sealed class EngineIntegrationTests
{
    [Fact]
    public void Arm_and_Trigger_have_the_same_names_in_the_same_order()
    {
        Assert.Equal(Enum.GetNames<Trigger>(), Enum.GetNames<Arm>());
        foreach (var trigger in Enum.GetValues<Trigger>())
            Assert.Equal(trigger.ToString(), ((Arm)(int)trigger).ToString());
    }

    [Theory]
    [InlineData("thompson", "managed:thompson")]
    [InlineData("rule", "managed:rule")]
    [InlineData("classBandit", "managed:classBandit")]
    [InlineData("", "managed:thompson")]
    public void Selector_falls_back_to_the_managed_engine(string policy, string name)
    {
        var engine = EngineSelector.Select(new EngineOptions { Policy = policy, Native = true }, NullLogger.Instance);
        Assert.Equal(name, engine.Name);

        var managedOnly = EngineSelector.Select(new EngineOptions { Policy = policy, Native = false }, NullLogger.Instance);
        Assert.Equal(name, managedOnly.Name);
    }

    [Fact]
    public void Selector_fails_fast_on_an_unknown_policy()
    {
        Assert.Throws<ArgumentException>(() =>
            EngineSelector.Select(new EngineOptions { Policy = "random", Native = false }, NullLogger.Instance));
    }

    [Fact]
    public void Picks_with_the_room_rng_are_reproducible()
    {
        static List<Arm> Run()
        {
            var engine = ManagedEngine.Create("thompson");
            var rng = new SeededRandom(new RngState { Seed = 4242 });
            var arms = PlayerArms.Fresh(EngineConfig.Default);
            var picks = new List<Arm>();
            for (var k = 0; k < 25; k++)
            {
                var arm = engine.Pick(arms, engine.Class([arms]), rng);
                picks.Add(arm);
                engine.Update(arms, arm, k % 4 == 0 ? Outcome.Fell : Outcome.Resisted, EngineConstants.QuizWeight);
            }
            return picks;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Player_arms_round_trip_through_the_snapshot_json()
    {
        var engine = ManagedEngine.Create("thompson");
        var arms = PlayerArms.Fresh(EngineConfig.Default);
        engine.Update(arms, Arm.Friend, Outcome.Fell, EngineConstants.ProbeWeight);
        engine.Update(arms, Arm.Urgency, Outcome.Partial, EngineConstants.QuizWeight);
        engine.Pick(arms, engine.Class([arms]), new SeededRandom(new RngState { Seed = 1 }));

        var json = JsonSerializer.Serialize(arms, HacekJson.Options);
        var back = JsonSerializer.Deserialize<PlayerArms>(json, HacekJson.Options)!;

        Assert.Equal(arms.Alpha, back.Alpha);
        Assert.Equal(arms.Beta, back.Beta);
        Assert.Equal(arms.Events, back.Events);
        Assert.Equal(arms.LastPicks, back.LastPicks);
    }
}
