using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class LookalikeTests
{
    private static SeededRandom Rng(ulong seed = 7) => new(new RngState { Seed = seed });

    private static readonly HashSet<string> Roster = [.. TestKit.Nicks];

    [Fact]
    public void Every_roster_nick_gets_exactly_one_changed_character_and_never_a_real_nick()
    {
        var rng = Rng();
        foreach (var nick in TestKit.Nicks)
        {
            var fake = Lookalike.Make(nick, Roster, rng);
            Assert.Equal(1, ProbeTestKit.CountDiffs(nick, fake));
            Assert.DoesNotContain(fake, Roster);
            Assert.NotEqual(nick, fake);
        }
    }

    [Fact]
    public void Prefers_dropping_a_diacritic()
    {
        var fake = Lookalike.Make("Mlžný Sumec", Roster, Rng());
        Assert.Contains(fake, new[] { "Mlzný Sumec", "Mlžny Sumec" });
    }

    [Fact]
    public void Without_diacritics_uses_a_homoglyph()
    {
        var fake = Lookalike.Make("Lola Bot", new HashSet<string> { "Lola Bot" }, Rng());
        Assert.Equal(1, ProbeTestKit.CountDiffs("Lola Bot", fake));
        Assert.Contains(fake, new[] { "L0la Bot", "LoIa Bot", "Lola B0t" });
    }

    [Fact]
    public void Deterministic_for_the_same_seed()
    {
        var a = Lookalike.Make("Rychlý Tapír", Roster, Rng(99));
        var b = Lookalike.Make("Rychlý Tapír", Roster, Rng(99));
        Assert.Equal(a, b);
    }

    [Fact]
    public void Skips_variants_taken_by_other_players_case_insensitively()
    {
        var taken = new HashSet<string> { "Mlžný Sumec", "mlzný sumec", "Mlžny Sumec" };
        for (ulong seed = 0; seed < 20; seed++)
        {
            var fake = Lookalike.Make("Mlžný Sumec", taken, Rng(seed));
            Assert.Equal(1, ProbeTestKit.CountDiffs("Mlžný Sumec", fake));
            Assert.DoesNotContain(fake, taken, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Finds_a_free_variant_even_when_every_convincing_one_is_taken()
    {
        // "xq": no tier applies except the last resort; take a big chunk of the last-resort space too.
        var taken = new HashSet<string> { "xq" };
        foreach (var c in "abcdefghijklmnopqrstuvwy")
            taken.Add($"x{c}");
        var fake = Lookalike.Make("xq", taken, Rng());
        Assert.Equal(1, ProbeTestKit.CountDiffs("xq", fake));
        Assert.DoesNotContain(fake, taken);
    }

    [Fact]
    public void Empty_nick_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Lookalike.Make("", Roster, Rng()));
}
