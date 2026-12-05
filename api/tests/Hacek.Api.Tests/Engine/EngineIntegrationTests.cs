using System.Text.Json;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Engine;
using Hacek.Api.Infrastructure.Json;
using Hacek.Engine;
using Hacek.Engine.Native;
using Hacek.Api.Tests.Game.E2E;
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
    public void Selector_falls_back_to_the_managed_engine(string policy, string name)
    {
        // Native=true is harmless without the library; if a libhacek_engine.so sits next to the test assembly the
        // native engine runs instead, under the same policy.
        var nativeAvailable = RustEngine.TryLoad(string.IsNullOrEmpty(policy) ? "thompson" : policy, out _) is not null;
        var engine = EngineSelector.Select(new EngineOptions { Policy = policy, Native = true }, NullLogger.Instance);
        Assert.Equal(nativeAvailable ? name.Replace("managed:", "native:") : name, engine.Name);

        var missing = EngineSelector.Select(new EngineOptions { Policy = policy, Native = true }, NullLogger.Instance,
            "/nonexistent/libhacek_engine.so");
        Assert.Equal(name, missing.Name);

        var managedOnly = EngineSelector.Select(new EngineOptions { Policy = policy, Native = false }, NullLogger.Instance);
        Assert.Equal(name, managedOnly.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("lean")]
    [InlineData("LEAN")]
    public void Default_policy_is_lean_on_top_of_the_rule(string policy)
    {
        var managedOnly = EngineSelector.Select(new EngineOptions { Policy = policy, Native = false }, NullLogger.Instance);
        var lean = Assert.IsType<Hacek.Engine.Lean.LeanEngine>(managedOnly);
        Assert.Equal("lean[managed]+managed:rule", lean.Name);
        Assert.False(lean.Active); // 20 past lessons needed, none recorded

        var missing = EngineSelector.Select(new EngineOptions { Policy = policy, Native = true }, NullLogger.Instance,
            "/nonexistent/libhacek_engine.so");
        Assert.Equal("lean[managed]+managed:rule", missing.Name);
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

    [Fact]
    public void Selector_logs_which_engine_runs_without_personal_data()
    {
        var logger = new CapturingLogger();
        var engine = EngineSelector.Select(new EngineOptions { Policy = "rule", Native = true }, logger,
            "/nonexistent/libhacek_engine.so");

        Assert.Equal("managed:rule", engine.Name);
        Assert.Contains("Engine: managed:rule", logger.Lines);
        Assert.Contains(logger.Lines, l => l.Contains("native library not used (library not found)"));
        Assert.Single(logger.Lines, l => l.StartsWith("Engine: managed", StringComparison.Ordinal));
    }

    // ---- native library (runs only when HACEK_NATIVE_LIB points at libhacek_engine.so) ----

    private static string? NativeLibraryPath =>
        Environment.GetEnvironmentVariable("HACEK_NATIVE_LIB") is { Length: > 0 } p ? p : null;

    [Theory]
    [InlineData("thompson")]
    [InlineData("rule")]
    [InlineData("classBandit")]
    public void Selector_picks_the_native_engine_when_the_library_loads(string policy)
    {
        if (NativeLibraryPath is not { } path)
            return;
        var logger = new CapturingLogger();

        var engine = EngineSelector.Select(new EngineOptions { Policy = policy, Native = true }, logger, path);
        Assert.Equal($"native:{policy}", engine.Name);
        Assert.Contains($"Engine: native:{policy}", logger.Lines);

        var managed = EngineSelector.Select(new EngineOptions { Policy = policy, Native = false }, NullLogger.Instance, path);
        Assert.Equal($"managed:{policy}", managed.Name);
    }

    [Fact]
    public void Native_picks_with_the_room_rng_are_reproducible_and_resume_from_the_snapshot()
    {
        if (NativeLibraryPath is not { } path)
            return;
        var engine = EngineSelector.Select(new EngineOptions { Policy = "thompson", Native = true }, NullLogger.Instance, path);
        Assert.StartsWith("native:", engine.Name);

        var state = new RngState { Seed = 4242 };
        var rng = new SeededRandom(state);
        var arms = PlayerArms.Fresh(EngineConfig.Default);
        var picks = new List<Arm>();
        string? armsJson = null;
        RngState? rngAt10 = null;
        for (var k = 0; k < 25; k++)
        {
            if (k == 10)
            {
                armsJson = JsonSerializer.Serialize(arms, HacekJson.Options);
                rngAt10 = new RngState { Seed = state.Seed, Counter = state.Counter };
            }
            var arm = engine.Pick(arms, engine.Class([arms]), rng);
            picks.Add(arm);
            engine.Update(arms, arm, k % 4 == 0 ? Outcome.Fell : Outcome.Resisted, EngineConstants.QuizWeight);
        }

        var restored = JsonSerializer.Deserialize<PlayerArms>(armsJson!, HacekJson.Options)!;
        var rng2 = new SeededRandom(rngAt10!);
        for (var k = 10; k < 25; k++)
        {
            var arm = engine.Pick(restored, engine.Class([restored]), rng2);
            Assert.Equal(picks[k], arm);
            engine.Update(restored, arm, k % 4 == 0 ? Outcome.Fell : Outcome.Resisted, EngineConstants.QuizWeight);
        }
        Assert.Equal(arms.Alpha, restored.Alpha);
        Assert.Equal(state.Counter, rngAt10!.Counter);
    }
}
