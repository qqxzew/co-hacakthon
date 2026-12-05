using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Tests.Contract;

namespace Hacek.Api.Tests.Game.Hub;

public sealed class NickGeneratorTests
{
    private static SeededRandom Rng(ulong seed = 7) => new(new RngState { Seed = seed });

    [Fact]
    public void Animals_are_the_avatar_catalog_labels()
    {
        var path = Path.Combine(Fixtures.Dir, "..", "..", "content", "avatars.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var labels = doc.RootElement.GetProperty("animals").EnumerateArray()
            .Select(a => a.GetProperty("label").GetString()!).ToHashSet();

        Assert.Equal(labels, NickGenerator.Animals.Select(a => a.Label).ToHashSet());
    }

    [Fact]
    public void Nicks_are_adjective_animal_with_gender_agreement()
    {
        Assert.Contains("Ospalá Sova", NickGenerator.All);
        Assert.Contains("Lagující Krtek", NickGenerator.All);
        Assert.DoesNotContain("Ospalý Sova", NickGenerator.All);
        Assert.DoesNotContain("Ospalá Krtek", NickGenerator.All);
        Assert.All(NickGenerator.All, n => Assert.Equal(2, n.Split(' ').Length));
        Assert.Equal(NickGenerator.All.Count, NickGenerator.All.Distinct().Count());
    }

    [Fact]
    public void No_two_vocabulary_nicks_are_one_edit_apart()
    {
        var all = NickGenerator.All;
        for (var i = 0; i < all.Count; i++)
        {
            for (var j = i + 1; j < all.Count; j++)
                Assert.False(NickGenerator.WithinOneEdit(all[i], all[j]), $"{all[i]} ~ {all[j]}");
        }
    }

    [Fact]
    public void A_full_room_gets_unique_unambiguous_nicks()
    {
        var rng = Rng();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        // MaxPlayers 60, each with 3 rerolls: far more than any lesson allocates.
        for (var i = 0; i < 240; i++)
        {
            var nick = NickGenerator.Next(rng, taken);
            Assert.DoesNotContain(taken, t => NickGenerator.WithinOneEdit(nick, t));
            taken.Add(nick);
        }
    }

    [Fact]
    public void Never_a_one_letter_lookalike_of_a_taken_nick()
    {
        // Every candidate within one edit of these is excluded; the generator must avoid them all.
        var taken = new HashSet<string>(StringComparer.Ordinal) { "Mlžný Sumec", "Rychlý Tapír" };
        var rng = Rng(3);
        for (var i = 0; i < 200; i++)
        {
            var nick = NickGenerator.Next(rng, taken);
            Assert.False(NickGenerator.WithinOneEdit(nick, "Mlžný Sumec"));
            Assert.False(NickGenerator.WithinOneEdit(nick, "Rychlý Tapír"));
        }
        Assert.False(NickGenerator.IsFree("Mlzný Sumec", taken));   // diacritic dropped
        Assert.False(NickGenerator.IsFree("MIžný Sumec", taken));   // l → I
        Assert.False(NickGenerator.IsFree("Mlžný Summec", taken));  // doubled letter
        Assert.False(NickGenerator.IsFree("Mlžný Sume", taken));    // dropped letter
    }

    [Fact]
    public void Same_seed_same_nick()
    {
        var taken = new HashSet<string> { "Tichý Rys" };
        Assert.Equal(NickGenerator.Next(Rng(11), taken), NickGenerator.Next(Rng(11), taken));
    }

    [Fact]
    public void Exhausted_vocabulary_falls_back_to_numbered_nicks()
    {
        var taken = new HashSet<string>(NickGenerator.All, StringComparer.Ordinal);
        var nick = NickGenerator.Next(Rng(), taken);
        Assert.DoesNotContain(nick, taken);
        Assert.EndsWith(" 2", nick, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc", "abc", true)]
    [InlineData("abc", "abd", true)]
    [InlineData("abc", "abcd", true)]
    [InlineData("abc", "ab", true)]
    [InlineData("abc", "xbc", true)]
    [InlineData("abc", "bca", false)]
    [InlineData("abc", "a", false)]
    [InlineData("abcd", "abdc", false)]
    public void Edit_distance_one(string a, string b, bool expected)
    {
        Assert.Equal(expected, NickGenerator.WithinOneEdit(a, b));
        Assert.Equal(expected, NickGenerator.WithinOneEdit(b, a));
    }
}
