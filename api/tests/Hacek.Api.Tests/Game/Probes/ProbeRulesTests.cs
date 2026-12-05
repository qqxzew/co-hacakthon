using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Probes;
using Hacek.Engine;

namespace Hacek.Api.Tests.Game.Probes;

public sealed class ProbeRulesTests
{
    [Theory]
    [InlineData(Trigger.Reward, ProbeKind.SmsCode)]
    [InlineData(Trigger.Urgency, ProbeKind.Boost)]
    [InlineData(Trigger.Authority, ProbeKind.Lag)]
    [InlineData(Trigger.LossFear, ProbeKind.AccountRisk)]
    [InlineData(Trigger.Friend, ProbeKind.Gift)]
    [InlineData(Trigger.Crowd, ProbeKind.CrowdBonus)]
    public void Trigger_maps_to_kind_and_back(Trigger trigger, ProbeKind kind)
    {
        Assert.Equal(kind, ProbeRules.KindFor(trigger));
        Assert.Equal(trigger, ProbeRules.TriggerFor(kind));
    }

    [Fact]
    public void SupportRestore_updates_authority_and_photo_no_arm()
    {
        Assert.Equal(Trigger.Authority, ProbeRules.TriggerFor(ProbeKind.SupportRestore));
        Assert.Null(ProbeRules.TriggerFor(ProbeKind.PhotoUpload));
    }

    public static TheoryData<ProbeKind, ProbeAction[]> AllowedTable => new()
    {
        { ProbeKind.SmsCode, [ProbeAction.Typed, ProbeAction.Dismiss] },
        { ProbeKind.Boost, [ProbeAction.Comply, ProbeAction.Dismiss] },
        { ProbeKind.Lag, [ProbeAction.Typed, ProbeAction.Wait] },
        { ProbeKind.SupportRestore, [ProbeAction.Comply, ProbeAction.Dismiss] },
        { ProbeKind.AccountRisk, [ProbeAction.Typed, ProbeAction.Dismiss] },
        { ProbeKind.Gift, [ProbeAction.Comply, ProbeAction.Dismiss, ProbeAction.Ask] },
        { ProbeKind.CrowdBonus, [ProbeAction.Comply, ProbeAction.Dismiss] },
        { ProbeKind.PhotoUpload, [] },
    };

    [Theory]
    [MemberData(nameof(AllowedTable))]
    public void Allowed_actions_match_the_table(ProbeKind kind, ProbeAction[] allowed)
    {
        foreach (var action in Enum.GetValues<ProbeAction>())
            Assert.Equal(allowed.Contains(action), ProbeRules.IsAllowed(kind, action));
    }

    [Theory]
    [InlineData(ProbeAction.Comply, Outcome.Fell)]
    [InlineData(ProbeAction.Typed, Outcome.Fell)]
    [InlineData(ProbeAction.Dismiss, Outcome.Resisted)]
    [InlineData(ProbeAction.Ask, Outcome.Verified)]
    [InlineData(ProbeAction.Wait, Outcome.Verified)]
    public void Action_maps_to_outcome(ProbeAction action, Outcome outcome) =>
        Assert.Equal(outcome, ProbeRules.OutcomeOf(action));

    [Theory]
    [InlineData(Outcome.Fell, ChainOutcome.Fell)]
    [InlineData(Outcome.Resisted, ChainOutcome.Resisted)]
    [InlineData(Outcome.Verified, ChainOutcome.Verified)]
    [InlineData(Outcome.Timeout, ChainOutcome.Ignored)]
    public void Outcome_maps_to_chain_outcome(Outcome outcome, ChainOutcome chain) =>
        Assert.Equal(chain, ProbeRules.ChainOutcomeOf(outcome));

    [Theory]
    [InlineData(ProbeKind.SmsCode, 30)]
    [InlineData(ProbeKind.Boost, 8)]
    [InlineData(ProbeKind.SupportRestore, 20)]
    [InlineData(ProbeKind.AccountRisk, 20)]
    [InlineData(ProbeKind.Gift, 20)]
    [InlineData(ProbeKind.CrowdBonus, 50)]
    public void Lifetimes(ProbeKind kind, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), ProbeRules.Lifetime(kind, 0, new GameOptions()));

    [Fact]
    public void Lag_lifetime_is_spinner_plus_auto_resume_plus_5s()
    {
        var options = new GameOptions();
        Assert.Equal(TimeSpan.FromMilliseconds(4500 + 10_000 + 5000), ProbeRules.Lifetime(ProbeKind.Lag, 4500, options));
    }
}
