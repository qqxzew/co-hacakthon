using System.Text.Json;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Contract;

/// <summary>The HacekJson rules the fixtures alone can't prove (they only show valid data).</summary>
public sealed class JsonRulesTests
{
    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, HacekJson.Options)!;

    private static string Write<T>(T value) => JsonSerializer.Serialize(value, HacekJson.Options);

    [Fact]
    public void Iso_is_utc_with_milliseconds()
    {
        var local = new DateTimeOffset(2026, 12, 5, 10, 15, 40, 123, TimeSpan.FromHours(1));
        Assert.Equal("\"2026-12-05T09:15:40.123Z\"", Write(local));
        Assert.Equal(local, Read<DateTimeOffset>("\"2026-12-05T09:15:40.123Z\""));
        Assert.Equal(TimeSpan.Zero, Read<DateTimeOffset>("\"2026-12-05T09:15:40.123Z\"").Offset);
    }

    [Theory]
    [InlineData("\"2026-12-05T09:15:40Z\"")]          // no milliseconds
    [InlineData("\"2026-12-05T09:15:40.000+01:00\"")]  // not UTC
    [InlineData("\"2026-12-05 09:15:40.000Z\"")]
    [InlineData("1764926140000")]
    public void Iso_rejects_other_formats(string json) =>
        Assert.Throws<JsonException>(() => Read<DateTimeOffset>(json));

    [Fact]
    public void Nullable_keys_are_written_as_null_and_optional_keys_are_omitted()
    {
        Assert.Equal("""{"phase":"lobby","endsAt":null}""", Write(new PhaseChanged(Phase.Lobby, null)));
        Assert.Equal("""{"askId":null}""", Write(new ProbeActionResult(null)));
        Assert.Equal("""{"zoneId":"z1","text":"t"}""", Write(new Zone("z1", "t")));
    }

    [Fact]
    public void Enums_are_camel_case_strings_including_emoji_and_digits()
    {
        Assert.Equal("\"lossFear\"", Write(Trigger.LossFear));
        Assert.Equal("\"easyMoney\"", Write(World.EasyMoney));
        Assert.Equal("\"x2\"", Write(ShopItemId.X2));
        Assert.Equal("💀", JsonSerializer.Deserialize<string>(Write(Emoji.Skull)));
        Assert.Equal(Emoji.Fire, Read<Emoji>("\"🔥\""));
        Assert.Equal("""{"red":1,"yellow":2}""",
            Write<IReadOnlyDictionary<TeamColor, int>>(new Dictionary<TeamColor, int> { [TeamColor.Red] = 1, [TeamColor.Yellow] = 2 }));
    }

    [Theory]
    [InlineData("""{"askId":"a","fromNick":"n","sentIt":true,"pointsGained":1,"extra":1}""")]  // unknown key
    [InlineData("""{"askId":"a","fromNick":"n","pointsGained":1}""")]                          // missing nullable key
    [InlineData("""{"askId":null,"fromNick":"n","sentIt":true,"pointsGained":1}""")]          // null in non-nullable
    [InlineData("""{"askId":"a","fromNick":"n","sentIt":true,"pointsGained":"1"}""")]         // number as string
    [InlineData("""{"askId":"a","fromNick":"n","sentIt":true,"pointsGained":1.5}""")]         // Int with a fraction
    public void Strict_reading_rejects_off_contract_json(string json) =>
        Assert.Throws<JsonException>(() => Read<AskResolved>(json));

    [Theory]
    [InlineData("""{"kind":"tap"}""")]                            // missing required key in a union member
    [InlineData("""{"kind":"nope","zoneId":"z1"}""")]             // unknown discriminator
    [InlineData("""{"zoneId":"z1"}""")]                           // no discriminator (NotSupportedException without HacekJson's modifier)
    public void Unions_reject_bad_input(string json) =>
        Assert.Throws<JsonException>(() => Read<Answer>(json));

    [Fact]
    public void Enum_integers_and_unknown_names_are_rejected()
    {
        Assert.Throws<JsonException>(() => Read<Phase>("1"));
        Assert.Throws<JsonException>(() => Read<Phase>("\"pause\""));
    }

    // JsonStringEnumConverter falls back to Enum.TryParse: case-insensitive, trims, and accepts
    // flag lists, so "dismiss, typed" became ProbeAction.Ask and "typed, wait" an undefined 6.
    [Theory]
    [InlineData("\"Lobby\"")]
    [InlineData("\"LOBBY\"")]
    [InlineData("\" lobby\"")]
    [InlineData("\"lobby \"")]
    [InlineData("\"lobby, video\"")]
    [InlineData("\"lobby,video\"")]
    [InlineData("\"0\"")]
    [InlineData("null")]
    public void Enum_names_are_exact(string json) =>
        Assert.Throws<JsonException>(() => Read<Phase>(json));

    [Theory]
    [InlineData("\"typed, wait\"")]
    [InlineData("\"dismiss, typed\"")]
    [InlineData("\"Typed\"")]
    public void Probe_action_flag_lists_are_rejected(string json) =>
        Assert.Throws<JsonException>(() => Read<ProbeAction>(json));

    [Fact]
    public void Enum_rules_apply_to_nested_values_emoji_and_dictionary_keys()
    {
        Assert.Throws<JsonException>(() => Read<TeamColor>("\" red\""));
        Assert.Throws<JsonException>(() => Read<World>("\"family, sms\""));
        Assert.Throws<JsonException>(() => Read<ShopItemId>("\"shield, x2\""));
        Assert.Throws<JsonException>(() => Read<Emoji>("\"Laugh\""));
        Assert.Throws<JsonException>(() => Read<Dictionary<TeamColor, int>>("""{"Red":1}"""));
        Assert.Throws<JsonException>(() => Read<Dictionary<TeamColor, int>>("""{"red, blue":1}"""));
        Assert.Equal(new Dictionary<TeamColor, int> { [TeamColor.Red] = 1 }, Read<Dictionary<TeamColor, int>>("""{"red":1}"""));
        Assert.Equal(ProbeAction.Typed, Read<ProbeAction>("\"typed\""));
        Assert.Throws<JsonException>(() => Write((ProbeAction)6));
    }

    [Fact]
    public void Null_list_elements_are_rejected()
    {
        Assert.Throws<JsonException>(() => Read<Breakdown>("""{"trick":"urgency","lines":[null]}"""));
        Assert.Throws<JsonException>(() => Read<Breakdown>("""{"trick":"urgency","lines":null}"""));
        Assert.Throws<JsonException>(() => Read<List<Option>>("""[{"optionId":"a","text":"t"},null]"""));
        Assert.Throws<JsonException>(() => Read<Answer>("""{"kind":"swipe","marks":[null]}"""));
        Assert.Throws<JsonException>(() => Read<List<Answer>>("""[null]"""));
        Assert.Equal(["a", "b"], Read<Breakdown>("""{"trick":"urgency","lines":["a","b"]}""").Lines);
    }

    [Fact]
    public void Lists_of_unions_keep_their_discriminators()
    {
        IReadOnlyList<Answer> answers = [new TapAnswer("z1"), new OptionAnswer("o1")];
        Assert.Equal("""[{"kind":"tap","zoneId":"z1"},{"kind":"option","optionId":"o1"}]""", Write(answers));
        Assert.Equal(answers, Read<IReadOnlyList<Answer>>(Write(answers)));
    }

    [Fact]
    public void Paused_uses_the_contract_key()
    {
        Assert.Equal("""{"paused":true}""", Write(new Paused(true)));
        Assert.Equal(new Paused(false), Read<Paused>("""{"paused":false}"""));
    }
}
