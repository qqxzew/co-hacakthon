using Hacek.Engine;

namespace Hacek.Api.Features.Game.Domain;

/// <summary>The room's only randomness (content picks, chests, probe timing, θ sampling via
/// <see cref="IUniformSource"/>). Seeded per room; the state is part of the snapshot, so a restored room
/// continues the same sequence and tests are deterministic.</summary>
public interface IRandom : IUniformSource
{
    /// <summary>0 ≤ result &lt; maxExclusive.</summary>
    int Next(int maxExclusive);

    int Next(int minInclusive, int maxExclusive);

    bool Chance(double probability);

    T Pick<T>(IReadOnlyList<T> items);

    void Shuffle<T>(IList<T> items);
}

/// <summary>SplitMix64 over (Seed + Counter·γ): O(1) state (<see cref="RngState"/>), no hidden buffers.</summary>
public sealed class SeededRandom(RngState state) : IRandom
{
    private const ulong Gamma = 0x9E3779B97F4A7C15UL;

    public ulong NextUInt64()
    {
        state.Counter++;
        var z = unchecked(state.Seed + state.Counter * Gamma);
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        return z ^ (z >> 31);
    }

    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public int Next(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return (int)(((NextUInt64() >> 32) * (ulong)maxExclusive) >> 32);
    }

    public int Next(int minInclusive, int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minInclusive, maxExclusive);
        return minInclusive + Next(maxExclusive - minInclusive);
    }

    public bool Chance(double probability) => NextDouble() < probability;

    public T Pick<T>(IReadOnlyList<T> items)
    {
        ArgumentOutOfRangeException.ThrowIfZero(items.Count);
        return items[Next(items.Count)];
    }

    public void Shuffle<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
