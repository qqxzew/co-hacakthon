using Hacek.Api.Features.Game;

namespace Hacek.Api.Tests.Game.Hub;

public sealed class HubValidationTests
{
    [Theory]
    [InlineData("r3", true)]
    [InlineData("p-c44", true)]
    [InlineData("a_1-B", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("r 3", false)]
    [InlineData("r3/", false)]
    [InlineData("ž1", false)]
    [InlineData("r3\n", false)]
    public void Ids_are_short_ascii_tokens(string? id, bool ok) => Assert.Equal(ok, HubValidation.IsId(id));

    [Fact]
    public void Ids_are_at_most_64_chars()
    {
        Assert.True(HubValidation.IsId(new string('a', 64)));
        Assert.False(HubValidation.IsId(new string('a', 65)));
    }

    [Fact]
    public void World_sets_are_distinct_defined_and_at_most_six()
    {
        Assert.True(HubValidation.IsWorldSet([]));
        Assert.True(HubValidation.IsWorldSet([World.Gaming, World.Sms]));
        Assert.True(HubValidation.IsWorldSet(Enum.GetValues<World>()));
        Assert.False(HubValidation.IsWorldSet(null));
        Assert.False(HubValidation.IsWorldSet([World.Gaming, World.Gaming]));
        Assert.False(HubValidation.IsWorldSet([(World)99]));
    }

    [Fact]
    public void Answers_are_checked_per_kind()
    {
        Assert.True(HubValidation.IsAnswer(new TapAnswer("z5")));
        Assert.True(HubValidation.IsAnswer(new OptionAnswer("o2")));
        Assert.True(HubValidation.IsAnswer(new StopAnswer("i3")));
        Assert.True(HubValidation.IsAnswer(new BetAnswer("o1", 0)));
        Assert.True(HubValidation.IsAnswer(new BetAnswer("o1", 100)));
        Assert.True(HubValidation.IsAnswer(new SwipeAnswer([new SwipeMark("k1", true), new SwipeMark("k2", false)])));

        Assert.False(HubValidation.IsAnswer(null));
        Assert.False(HubValidation.IsAnswer(new TapAnswer("")));
        Assert.False(HubValidation.IsAnswer(new BetAnswer("o1", -1)));
        Assert.False(HubValidation.IsAnswer(new BetAnswer("o1", 101)));
        Assert.False(HubValidation.IsAnswer(new SwipeAnswer([])));
        Assert.False(HubValidation.IsAnswer(new SwipeAnswer([new SwipeMark("k1", true), new SwipeMark("k1", false)])));
        Assert.False(HubValidation.IsAnswer(new SwipeAnswer([.. Enumerable.Range(1, 11).Select(i => new SwipeMark($"k{i}", true))])));
        Assert.False(HubValidation.IsAnswer(new SwipeAnswer([new SwipeMark("bad id", true)])));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Chest_slots_are_0_to_2(int slot, bool ok) => Assert.Equal(ok, HubValidation.IsSlot(slot));

    [Fact]
    public void Avatar_choices_need_a_well_formed_id()
    {
        Assert.True(HubValidation.IsAvatarChoice(new SkinChoice("default-1")));
        Assert.True(HubValidation.IsAvatarChoice(new AnimalChoice("mole")));
        Assert.True(HubValidation.IsAvatarChoice(new PhotoChoice()));
        Assert.False(HubValidation.IsAvatarChoice(new SkinChoice("")));
        Assert.False(HubValidation.IsAvatarChoice(null));
    }

    [Theory]
    [InlineData("K7M2QX", "K7M2QX")]
    [InlineData("k7m2qx", "K7M2QX")]
    [InlineData("K7M2Q", null)]
    [InlineData("K7M2QXX", null)]
    [InlineData("K7M2QI", null)]   // I is not in the alphabet
    [InlineData("K7M2Q0", null)]   // 0 is not in the alphabet
    [InlineData(" K7M2Q", null)]
    [InlineData(null, null)]
    public void Codes_are_upper_cased_then_matched(string? code, string? expected) =>
        Assert.Equal(expected, HubValidation.NormalizeCode(code));

    [Fact]
    public void Session_ids_and_tokens()
    {
        Assert.True(HubValidation.IsSessionId("00000000-0000-4000-8000-000000000001"));
        Assert.False(HubValidation.IsSessionId("not-a-uuid"));
        Assert.False(HubValidation.IsSessionId(null));

        Assert.True(HubValidation.IsOptionalToken(null));
        Assert.True(HubValidation.IsOptionalToken(new string('t', 64)));
        Assert.False(HubValidation.IsOptionalToken(new string('t', 65)));

        Assert.True(HubValidation.IsToken("abc"));
        Assert.False(HubValidation.IsToken(null));
        Assert.False(HubValidation.IsToken(new string('t', 65)));
    }
}
