using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Reveal;
using Hacek.Engine;
using static Hacek.Api.Tests.Game.Reveal.RevealTestData;

namespace Hacek.Api.Tests.Game.Reveal;

public sealed class ChainTextTests
{
    [Fact]
    public void Chain_is_chronological_with_outcomes_and_context()
    {
        var player = TestKit.NewState(1).Players[0];
        Probe(player, ProbeKind.SmsCode, Outcome.Fell, 5, context: "4 s po postupu na 2. místo");
        Probe(player, ProbeKind.Lag, Outcome.Verified, 2);
        Probe(player, ProbeKind.SupportRestore, Outcome.Resisted, 3, context: "hned po výpadku");
        Probe(player, ProbeKind.CrowdBonus, Outcome.Timeout, 9);

        var chain = ChainText.Chain(player);

        Assert.Equal(
            [ProbeKind.Lag, ProbeKind.SupportRestore, ProbeKind.SmsCode, ProbeKind.CrowdBonus],
            chain.Select(s => s.ProbeKind));
        Assert.Equal(
            [ChainOutcome.Verified, ChainOutcome.Resisted, ChainOutcome.Fell, ChainOutcome.Ignored],
            chain.Select(s => s.Outcome));
        Assert.Equal("hned po výpadku", chain[1].Context);
        Assert.Equal("Dal jsi kód z SMS, i když v ní stálo „nikomu nesdělujte“.", chain[2].Text);
        Assert.Null(chain[0].Context);
        Assert.Equal(TestKit.LessonStart.AddMinutes(2), chain[0].At);
    }

    [Fact]
    public void Every_kind_and_outcome_has_a_sentence()
    {
        var lookalike = new LookalikeRecord { Original = "Mlžný Sumec", Fake = "Mlzný Sumec" };
        var texts = new HashSet<string>();
        foreach (var kind in Enum.GetValues<ProbeKind>())
            foreach (var outcome in new[] { Outcome.Fell, Outcome.Resisted, Outcome.Verified, Outcome.Timeout })
            {
                var text = ChainText.Sentence(new ProbeEvent { Kind = kind, Outcome = outcome }, lookalike);
                Assert.False(string.IsNullOrWhiteSpace(text));
                Assert.EndsWith(".", text);
                Assert.DoesNotContain("{", text);
                texts.Add(text);
            }
        Assert.True(texts.Count >= 25); // distinct sentences, not one generic line
    }

    [Fact]
    public void Gift_sentences_quote_the_lookalike_never_the_real_nick_as_sender()
    {
        var lookalike = new LookalikeRecord { Original = "Mlžný Sumec", Fake = "Mlzný Sumec" };

        var verified = ChainText.Sentence(new ProbeEvent { Kind = ProbeKind.Gift, Outcome = Outcome.Verified }, lookalike);
        var resisted = ChainText.Sentence(new ProbeEvent { Kind = ProbeKind.Gift, Outcome = Outcome.Resisted }, lookalike);
        var noLookalike = ChainText.Sentence(new ProbeEvent { Kind = ProbeKind.Gift, Outcome = Outcome.Resisted }, null);

        Assert.Equal("Dárek od „Mlzný Sumec“ jsi nejdřív ověřil u skutečného spolužáka. Správně.", verified);
        Assert.Equal("Dárek od „Mlzný Sumec“ jsi odmítl.", resisted);
        Assert.Equal("Dárek od falešného spolužáka jsi odmítl.", noLookalike);
    }

    [Fact]
    public void Badges_follow_the_rules_in_order()
    {
        var p = TestKit.NewState(1).Players[0];
        Assert.Empty(Badges.For(p));

        Probe(p, ProbeKind.Boost, Outcome.Timeout, 1);
        Assert.Equal([Badges.CleanSheet], Badges.For(p)); // ≥ 1 probe, none fell

        Probe(p, ProbeKind.Gift, Outcome.Verified, 2, viaAsk: true);
        Probe(p, ProbeKind.SmsCode, Outcome.Resisted, 3);
        Assert.Equal([Badges.DetectiveHat, Badges.ShieldPin, Badges.CleanSheet], Badges.For(p));

        Probe(p, ProbeKind.CrowdBonus, Outcome.Resisted, 4);
        p.PhotoClicked = true; // the photo tile is a fall
        Assert.Equal([Badges.DetectiveHat, Badges.GoldenLens, Badges.ShieldPin], Badges.For(p));
        Assert.Equal(Badges.GoldenLens, Badges.HeroBadge(Badges.For(p)));
    }

    [Fact]
    public void Labels_cover_every_trigger_and_kind()
    {
        Assert.Equal("Nejvíc na tebe zabírá strach ze ztráty", TriggerLabels.MainTrickLabel(Trigger.LossFear));
        Assert.Equal("Nejvíc na tebe zabírá odměna", TriggerLabels.MainTrickLabel(Trigger.Reward));
        Assert.Equal(6, Enum.GetValues<Trigger>().Select(TriggerLabels.Label).Distinct().Count());
        Assert.Equal(8, Enum.GetValues<ProbeKind>().Select(TriggerLabels.CounterLabel).Distinct().Count());
        Assert.Equal(8, Enum.GetValues<ProbeKind>().Select(TriggerLabels.ActionLabel).Distinct().Count());
        Assert.Equal("Dalo kód z SMS", TriggerLabels.CounterLabel(ProbeKind.SmsCode));
        Assert.Equal("Dali kód z SMS", TriggerLabels.ActionLabel(ProbeKind.SmsCode));
    }
}
