// Owner: rooms-hub. Pure (used by the Join/RerollNick handlers). Czech, kid-friendly, no free text ever.

using Hacek.Api.Features.Game.Domain;

namespace Hacek.Api.Features.Game;

public static class NickGenerator
{
    /// <summary>Animal labels of content/avatars.json with their grammatical gender (a test keeps them in sync).</summary>
    public static readonly IReadOnlyList<(string Label, bool Feminine)> Animals =
    [
        ("Sumec", false), ("Krtek", false), ("Tapír", false), ("Jezevec", false),
        ("Lemur", false), ("Rys", false), ("Kapr", false), ("Sova", true),
    ];

    /// <summary>(masculine, feminine) forms. No two forms of the same gender are one edit apart.</summary>
    public static readonly IReadOnlyList<(string Masculine, string Feminine)> Adjectives =
    [
        ("Lagující", "Lagující"), ("Mlžný", "Mlžná"), ("Rychlý", "Rychlá"), ("Turbo", "Turbo"),
        ("Tichý", "Tichá"), ("Hbitý", "Hbitá"), ("Ospalý", "Ospalá"), ("Zmatený", "Zmatená"),
        ("Bystrý", "Bystrá"), ("Líný", "Líná"), ("Divoký", "Divoká"), ("Veselý", "Veselá"),
        ("Zlatý", "Zlatá"), ("Statečný", "Statečná"), ("Chytrý", "Chytrá"), ("Mazaný", "Mazaná"),
        ("Pixelový", "Pixelová"), ("Neonový", "Neonová"), ("Kosmický", "Kosmická"), ("Tajemný", "Tajemná"),
        ("Bleskový", "Blesková"), ("Ledový", "Ledová"), ("Ohnivý", "Ohnivá"), ("Duhový", "Duhová"),
        ("Tančící", "Tančící"), ("Létající", "Létající"), ("Zvědavý", "Zvědavá"), ("Hladový", "Hladová"),
        ("Šikovný", "Šikovná"), ("Usměvavý", "Usměvavá"), ("Klidný", "Klidná"), ("Noční", "Noční"),
        ("Čiperný", "Čiperná"), ("Hravý", "Hravá"), ("Vtipný", "Vtipná"), ("Stříbrný", "Stříbrná"),
    ];

    /// <summary>Every "{Adjective} {Animal}" combination, in a fixed order (deterministic picks for a seed).</summary>
    public static readonly IReadOnlyList<string> All = BuildAll();

    /// <summary>"{Adjective} {Animal}" with grammatical gender agreement (e.g. "Lagující Krtek", "Ospalá Sova"),
    /// animals from content/avatars.json labels. Never returns a nick in <paramref name="taken"/>, and never one
    /// that is a one-letter lookalike of a taken nick (so probe lookalikes stay unambiguous).</summary>
    public static string Next(IRandom rng, IReadOnlySet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(taken);

        var free = All.Where(n => IsFree(n, taken)).ToList();
        if (free.Count > 0)
            return rng.Pick(free);

        // Far beyond MaxPlayers + rerolls: numbered variants ("Rychlý Rys 2"), still unique and unambiguous.
        for (var suffix = 2; ; suffix++)
        {
            var numbered = All.Select(n => $"{n} {suffix}").Where(n => IsFree(n, taken)).ToList();
            if (numbered.Count > 0)
                return rng.Pick(numbered);
        }
    }

    /// <summary>Not taken and not within one edit (insert, delete, substitute) of a taken nick.</summary>
    public static bool IsFree(string nick, IReadOnlySet<string> taken)
    {
        foreach (var other in taken)
        {
            if (WithinOneEdit(nick, other))
                return false;
        }
        return true;
    }

    /// <summary>Levenshtein distance ≤ 1 (ordinal; equal strings count).</summary>
    public static bool WithinOneEdit(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1)
            return false;
        if (a.Length > b.Length)
            (a, b) = (b, a);

        var i = 0;
        while (i < a.Length && a[i] == b[i])
            i++;
        if (i == a.Length)
            return true; // equal, or b has one extra trailing char

        return a.Length == b.Length
            ? a.AsSpan(i + 1).SequenceEqual(b.AsSpan(i + 1))   // one substitution
            : a.AsSpan(i).SequenceEqual(b.AsSpan(i + 1));      // one insertion into a
    }

    private static List<string> BuildAll()
    {
        var all = new List<string>(Animals.Count * Adjectives.Count);
        foreach (var (animal, feminine) in Animals)
        {
            foreach (var (masculine, femForm) in Adjectives)
                all.Add($"{(feminine ? femForm : masculine)} {animal}");
        }
        return all;
    }
}
