using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Contract;

/// <summary>Every fixture deserializes into its C# record and serializes back to identical JSON.</summary>
public sealed class ContractTests
{
    public static TheoryData<string> MappedFixtures() =>
        new(Fixtures.AllFiles().Where(f => !Fixtures.Special.Contains(f)));

    [Theory]
    [MemberData(nameof(MappedFixtures))]
    public void Fixture_round_trips_through_its_record(string file)
    {
        var type = Fixtures.TypeFor(file);
        Assert.True(type is not null, $"{file} matches no pattern in fixtures/README.md.");

        var original = Fixtures.Load(file);
        object? value;
        try
        {
            value = JsonSerializer.Deserialize(original, type, HacekJson.Options);
        }
        catch (JsonException ex)
        {
            Assert.Fail($"{file} does not deserialize into {type.Name}: {ex.Message}");
            return;
        }

        var roundTripped = JsonSerializer.SerializeToNode(value, type, HacekJson.Options);
        var diffs = JsonDiff.Compare(original, roundTripped);
        Assert.True(diffs.Count == 0,
            $"{file} ({type.Name}) changed in the round-trip:\n  {string.Join("\n  ", diffs)}");
    }

    [Fact]
    public void Every_fixture_is_mapped_or_listed_as_special()
    {
        var files = Fixtures.AllFiles().ToList();
        Assert.NotEmpty(files);

        var unmapped = files.Where(f => Fixtures.TypeFor(f) is null && !Fixtures.Special.Contains(f)).ToList();
        Assert.True(unmapped.Count == 0,
            $"Fixtures with no type (add a pattern or list them as special): {string.Join(", ", unmapped)}");

        var mappedSpecial = files.Where(f => Fixtures.TypeFor(f) is not null && Fixtures.Special.Contains(f)).ToList();
        Assert.True(mappedSpecial.Count == 0, $"Special fixtures that also match a pattern: {string.Join(", ", mappedSpecial)}");

        var missingSpecial = Fixtures.Special.Where(f => !files.Contains(f)).ToList();
        Assert.True(missingSpecial.Count == 0, $"Special fixtures missing: {string.Join(", ", missingSpecial)}");
    }

    [Fact]
    public void Unions_write_the_discriminator_first()
    {
        var json = JsonSerializer.Serialize<ProbePayload>(new GiftPayload("Mlzný Sumec", "Skin"), HacekJson.Options);
        Assert.StartsWith("""{"kind":"gift",""", json);

        json = JsonSerializer.Serialize<ChestItem>(new ChestTake(250, "Rychlý Tapír"), HacekJson.Options);
        Assert.StartsWith("""{"item":"take",""", json);
    }

    [Fact]
    public void Discriminator_may_come_last()
    {
        var answer = JsonSerializer.Deserialize<Answer>("""{"zoneId":"z5","kind":"tap"}""", HacekJson.Options);
        Assert.Equal(new TapAnswer("z5"), answer);
    }
}
