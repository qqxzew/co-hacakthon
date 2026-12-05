using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Game;
using Hacek.Api.Features.Rooms;
using Hacek.Api.Infrastructure.Json;

namespace Hacek.Api.Tests.Contract;

/// <summary>Contract value rules that the JSON shape alone doesn't carry: literal ranges, the
/// scenario kinds subset, share rounding and hub error strings.</summary>
public sealed class ContractRulesTests
{
    private static List<ValidationResult> Validate(object value)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);
        return results;
    }

    private static JsonObject ScenarioInputJson() =>
        Assert.IsType<JsonObject>(Fixtures.Load("admin-scenario-input.json"));

    [Fact]
    public void Scenario_kinds_reject_domain()
    {
        var json = ScenarioInputJson();
        json["kinds"] = new JsonArray("domain");
        Assert.Throws<JsonException>(() => json.Deserialize<ScenarioInput>(HacekJson.Options));
    }

    [Fact]
    public void Scenario_kinds_need_at_least_one_and_level_is_1_to_3()
    {
        var valid = ScenarioInputJson().Deserialize<ScenarioInput>(HacekJson.Options)!;
        Assert.Empty(Validate(valid));

        Assert.Contains(Validate(valid with { Kinds = [] }), r => r.MemberNames.Contains(nameof(ScenarioInput.Kinds)));
        Assert.Contains(Validate(valid with { Level = 4 }), r => r.MemberNames.Contains(nameof(ScenarioInput.Level)));
    }

    [Fact]
    public void Scenario_kinds_are_round_kinds_without_domain()
    {
        var roundKinds = Enum.GetNames<RoundKind>().Where(n => n != nameof(RoundKind.Domain));
        Assert.Equal(roundKinds.Order(), Enum.GetNames<ScenarioKind>().Order());
    }

    [Theory]
    [InlineData(7, 10, true)]
    [InlineData(9, 25, true)]
    [InlineData(6, 15, false)]
    [InlineData(42, 15, false)]
    [InlineData(8, 9, false)]
    [InlineData(8, 26, false)]
    public void Create_room_grade_and_quiz_minutes_are_in_range(int grade, int quizMinutes, bool valid) =>
        Assert.Equal(valid, Validate(new CreateRoom(grade, quizMinutes, true, true, true)).Count == 0);

    [Fact]
    public void Breakdown_has_at_most_three_lines()
    {
        Assert.Empty(Validate(new Breakdown(Trigger.Urgency, ["a", "b", "c"])));
        Assert.NotEmpty(Validate(new Breakdown(Trigger.Urgency, ["a", "b", "c", "d"])));
    }

    [Fact]
    public void Bet_percent_is_0_to_100()
    {
        Assert.Empty(Validate(new BetAnswer("o1", 0)));
        Assert.Empty(Validate(new BetAnswer("o1", 100)));
        Assert.NotEmpty(Validate(new BetAnswer("o1", 101)));
        Assert.NotEmpty(Validate(new BetAnswer("o1", -1)));
    }

    [Fact]
    public void Shares_are_rounded_to_a_tenth_and_hidden_below_ten_players()
    {
        Assert.Equal(0.3, Shares.Of(3, 10));
        Assert.Equal("""{"label":"l","share":0.3}""",
            JsonSerializer.Serialize(new RevealCounter("l", Shares.Of(3, 10)), HacekJson.Options));
        Assert.Equal(0.1, Shares.Of(1, 10));
        Assert.Equal(0.2, Shares.Of(5, 33));    // 0.1515 → 0.2
        Assert.Equal(0.3, Shares.Of(5, 20));    // 0.25 → 0.3 (half away from zero)
        Assert.Equal(1.0, Shares.Of(12, 12));
        Assert.Equal(0.0, Shares.Of(0, 10));
        Assert.Null(Shares.Of(3, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => Shares.Of(11, 10));
    }

    [Fact]
    public void Hub_error_messages_are_the_camel_case_codes()
    {
        foreach (var code in Enum.GetValues<HubErrorCode>())
        {
            var wire = JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(code, HacekJson.Options));
            Assert.Equal(wire, code.WireName());
            Assert.Equal(wire, code.ToHubException().Message);
        }
        Assert.Equal("roomNotFound", HubErrorCode.RoomNotFound.ToHubException().Message);
    }

    [Fact]
    public void Hub_error_codes_cover_every_code_in_hub_errors_json()
    {
        var methods = Assert.IsType<JsonObject>(Fixtures.Load("hub-errors.json")["methods"]);
        var used = methods.SelectMany(m => m.Value!.AsArray().Select(c => c!.GetValue<string>())).ToHashSet();
        var names = Enum.GetValues<HubErrorCode>().Select(c => c.WireName()).ToHashSet();
        Assert.Subset(names, used);
    }
}
