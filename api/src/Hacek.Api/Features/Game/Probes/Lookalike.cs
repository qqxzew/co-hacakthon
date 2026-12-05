// Owner: probes. Used by gift probes and by personal friend rounds (RoundBuilder).

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game.Probes;

public static class Lookalike
{
    // Tier 1: drop a diacritic ("Mlžný" → "Mlzný"): the most convincing change for Czech nicks.
    private static readonly Dictionary<char, char> DropDiacritic = new()
    {
        ['á'] = 'a', ['č'] = 'c', ['ď'] = 'd', ['é'] = 'e', ['ě'] = 'e', ['í'] = 'i', ['ň'] = 'n', ['ó'] = 'o',
        ['ř'] = 'r', ['š'] = 's', ['ť'] = 't', ['ú'] = 'u', ['ů'] = 'u', ['ý'] = 'y', ['ž'] = 'z',
        ['Á'] = 'A', ['Č'] = 'C', ['Ď'] = 'D', ['É'] = 'E', ['Ě'] = 'E', ['Í'] = 'I', ['Ň'] = 'N', ['Ó'] = 'O',
        ['Ř'] = 'R', ['Š'] = 'S', ['Ť'] = 'T', ['Ú'] = 'U', ['Ů'] = 'U', ['Ý'] = 'Y', ['Ž'] = 'Z',
    };

    // Tier 2: homoglyph swap ("l" ↔ "I", "o" → "0").
    private static readonly Dictionary<char, char> Homoglyph = new()
    {
        ['l'] = 'I', ['I'] = 'l', ['o'] = '0', ['O'] = '0', ['0'] = 'O', ['1'] = 'l',
    };

    // Tier 3: add a diacritic ("Sova" → "Sová").
    private static readonly Dictionary<char, char> AddDiacritic = new()
    {
        ['a'] = 'á', ['c'] = 'č', ['d'] = 'ď', ['e'] = 'é', ['i'] = 'í', ['n'] = 'ň', ['o'] = 'ó', ['r'] = 'ř',
        ['s'] = 'š', ['t'] = 'ť', ['u'] = 'ů', ['y'] = 'ý', ['z'] = 'ž',
        ['A'] = 'Á', ['C'] = 'Č', ['E'] = 'É', ['R'] = 'Ř', ['S'] = 'Š', ['T'] = 'Ť', ['U'] = 'Ú', ['Z'] = 'Ž',
    };

    // Tier 4: a similar-looking letter ("m" → "n", "u" → "v").
    private static readonly Dictionary<char, char> Similar = new()
    {
        ['m'] = 'n', ['n'] = 'm', ['u'] = 'v', ['v'] = 'u', ['c'] = 'e', ['e'] = 'c', ['b'] = 'd', ['d'] = 'b',
        ['p'] = 'q', ['q'] = 'p', ['h'] = 'b', ['k'] = 'h', ['M'] = 'N', ['N'] = 'M', ['V'] = 'U', ['U'] = 'V',
    };

    private static readonly IReadOnlyList<Dictionary<char, char>> Tiers = [DropDiacritic, Homoglyph, AddDiacritic, Similar];

    private const string LastResortChars = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>The nick with exactly one character changed (diacritic dropped "ž"→"z", "l"↔"I", "o"→"0",
    /// similar letter...), never equal to any nick in <paramref name="takenNicks"/> (all real nicks of the room,
    /// compared case-insensitively). Same length as the original: exactly one position differs. Deterministic for
    /// a given RNG state; the most convincing tier that yields a free candidate wins.</summary>
    public static string Make(string nick, IReadOnlySet<string> takenNicks, IRandom rng)
    {
        ArgumentException.ThrowIfNullOrEmpty(nick);
        var taken = new HashSet<string>(takenNicks, StringComparer.OrdinalIgnoreCase) { nick };

        foreach (var tier in Tiers)
        {
            var candidates = new List<string>();
            for (var i = 0; i < nick.Length; i++)
                if (tier.TryGetValue(nick[i], out var replacement))
                    AddIfFree(candidates, taken, Replace(nick, i, replacement));
            if (candidates.Count > 0)
                return rng.Pick(candidates);
        }

        // Last resort (every convincing variant is taken): any other character at any position. The taken set is
        // finite and there are |positions| × 35 variants, so this always finds one for a non-empty nick.
        var rest = new List<string>();
        for (var i = 0; i < nick.Length; i++)
            foreach (var c in LastResortChars)
                if (c != char.ToLowerInvariant(nick[i]))
                    AddIfFree(rest, taken, Replace(nick, i, char.IsUpper(nick[i]) ? char.ToUpperInvariant(c) : c));
        if (rest.Count > 0)
            return rng.Pick(rest);
        throw new InvalidOperationException("No lookalike available.");
    }

    private static void AddIfFree(List<string> candidates, HashSet<string> taken, string candidate)
    {
        if (!taken.Contains(candidate) && !candidates.Contains(candidate, StringComparer.Ordinal))
            candidates.Add(candidate);
    }

    private static string Replace(string s, int index, char c) =>
        string.Create(s.Length, (s, index, c), static (span, st) =>
        {
            st.s.AsSpan().CopyTo(span);
            span[st.index] = st.c;
        });
}
