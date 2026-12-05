using System.Text.Json.Nodes;

namespace Hacek.Engine.Tests;

/// <summary>Seeded uniform source (SplitMix64, same generator as the API's SeededRandom).</summary>
internal sealed class SplitMixSource(ulong seed) : IUniformSource
{
    private ulong _state = seed;

    public int Calls { get; private set; }

    public double NextDouble()
    {
        Calls++;
        _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
        var z = _state;
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }
}

/// <summary>A sampler that returns a fixed θ (golden picks through the engine) and records what it was given.</summary>
internal sealed class FixedThetaSampler(params double[] theta) : IThetaSampler
{
    public PlayerArms? LastArms { get; private set; }
    public int Calls { get; private set; }

    public void Sample(PlayerArms arms, ClassStats cls, IUniformSource rng, Span<double> output)
    {
        Calls++;
        LastArms = arms;
        theta.AsSpan().CopyTo(output);
    }
}

internal static class Fixtures
{
    public static readonly string[] ArmNames = ["urgency", "reward", "authority", "lossFear", "friend", "crowd"];

    public static Arm ArmOf(string name)
    {
        var i = Array.IndexOf(ArmNames, name);
        return i >= 0 ? (Arm)i : throw new ArgumentException($"Unknown arm '{name}'.");
    }

    public static Outcome OutcomeOf(string name) => name switch
    {
        "fell" => Outcome.Fell,
        "partial" => Outcome.Partial,
        "resisted" => Outcome.Resisted,
        "verified" => Outcome.Verified,
        "timeout" => Outcome.Timeout,
        _ => throw new ArgumentException($"Unknown outcome '{name}'."),
    };

    public static JsonObject Golden()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "contracts", "fixtures", "engine-golden.json");
            if (File.Exists(path))
                return JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        }
        throw new FileNotFoundException($"No contracts/fixtures/engine-golden.json above {AppContext.BaseDirectory}.");
    }

    /// <summary>Arms with the given touched flags (Events 1 or 0) and the flat Beta(1, 1) start.</summary>
    public static PlayerArms Touched(params bool[] touched)
    {
        var arms = PlayerArms.Fresh(EngineConfig.Default);
        for (var i = 0; i < touched.Length; i++)
            arms.Events[i] = touched[i] ? 1 : 0;
        return arms;
    }

    public static PlayerArms AllTouched() => Touched(true, true, true, true, true, true);

    public static double[] Doubles(JsonNode? node) => [.. node!.AsArray().Select(n => n!.GetValue<double>())];

    public static bool[] Bools(JsonNode? node) => [.. node!.AsArray().Select(n => n!.GetValue<bool>())];

    public static List<Arm> Arms(JsonNode? node) => [.. node!.AsArray().Select(n => ArmOf(n!.GetValue<string>()))];
}
