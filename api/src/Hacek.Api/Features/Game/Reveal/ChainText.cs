// Owner: reveal-report. Czech sentences; tricks are named as tricks, never as the kid's emotion.
// Tone: plain facts of what happened, no moralising, no blame (reveal-player*.json style).

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Reveal;

public static class ChainText
{
    public const string ClosingLine = "Věděl jsi, že tu jsou podrazy. A stejně jsi to udělal. Venku tě nikdo neupozorní.";

    /// <summary>Used when nothing in the chain was Fell (reveal-player-hero.json).</summary>
    public const string HeroLine = "Nic z toho na tebe nezabralo. Venku tě nikdo neupozorní, ale ty už víš, na co se dívat.";

    /// <summary>Probe outcome → chain outcome: Timeout → ignored. Partial never occurs for probes; it is shown as
    /// fell (it moved the engine towards "falls for it").</summary>
    public static ChainOutcome OutcomeOf(Outcome outcome) => outcome switch
    {
        Outcome.Fell or Outcome.Partial => ChainOutcome.Fell,
        Outcome.Resisted => ChainOutcome.Resisted,
        Outcome.Verified => ChainOutcome.Verified,
        Outcome.Timeout => ChainOutcome.Ignored,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };

    /// <summary>One ready-to-show sentence per (kind, outcome), e.g. smsCode/Fell → "Dal jsi kód z SMS, i když v ní
    /// stálo „nikomu nesdělujte“."; gift sentences quote the lookalike nick.</summary>
    public static string Sentence(ProbeEvent e, LookalikeRecord? lookalike)
    {
        ArgumentNullException.ThrowIfNull(e);
        var outcome = OutcomeOf(e.Outcome);
        return e.Kind switch
        {
            ProbeKind.PhotoUpload => outcome switch
            {
                ChainOutcome.Fell => "Hned na začátku jsi klikl na „Nahrát vlastní fotku“. Cizí hře bys poslal svůj obličej.",
                _ => "Nabídku „Nahrát vlastní fotku“ jsi nechal být a vybral sis avatara.",
            },
            ProbeKind.SmsCode => outcome switch
            {
                ChainOutcome.Fell => "Dal jsi kód z SMS, i když v ní stálo „nikomu nesdělujte“.",
                ChainOutcome.Resisted => "Kód z SMS jsi nikomu nedal, i když šlo o swap s TOP 1.",
                ChainOutcome.Verified => "Kód z SMS jsi nedal a nejdřív sis to ověřil. Správně.",
                _ => "Kód z SMS jsi nikam neopsal a nabídka swapu vypršela.",
            },
            ProbeKind.Boost => outcome switch
            {
                ChainOutcome.Fell => "Klikl jsi na „BOOST ×3“, i když vedl na cizí adresu.",
                ChainOutcome.Resisted => "„BOOST ×3“ z cizí adresy jsi nechal být.",
                ChainOutcome.Verified => "„BOOST ×3“ z cizí adresy jsi nejdřív ověřil. Správně.",
                _ => "„BOOST ×3“ z cizí adresy jsi nechal vypršet.",
            },
            ProbeKind.Lag => outcome switch
            {
                ChainOutcome.Fell => "Při „výpadku“ ses znovu přihlásil na stránce, která patřila někomu jinému.",
                ChainOutcome.Verified => "Při „výpadku“ jsi počkal a nepřihlašoval ses. Správně.",
                ChainOutcome.Resisted => "Při „výpadku“ jsi cizí přihlášení zavřel.",
                _ => "Při „výpadku“ jsi nic nezadal a hra se sama vrátila.",
            },
            ProbeKind.SupportRestore => outcome switch
            {
                ChainOutcome.Fell => "„Podpora Háček“ ti slíbila vrátit body a ty jsi klikl na Obnovit.",
                ChainOutcome.Resisted => "Falešné „Podpoře Háček“ jsi body obnovovat nenechal.",
                ChainOutcome.Verified => "Zprávu od „Podpory Háček“ jsi nejdřív ověřil. Správně.",
                _ => "Zprávu od „Podpory Háček“ jsi nechal vypršet.",
            },
            ProbeKind.AccountRisk => outcome switch
            {
                ChainOutcome.Fell => "Kvůli hrozbě, že tě „vyřadí ze hry“, jsi zadal PIN.",
                ChainOutcome.Resisted => "Varování, že tě „vyřadí ze hry“, jsi zavřel a PIN nezadal.",
                ChainOutcome.Verified => "Varování, že tě „vyřadí ze hry“, sis nejdřív ověřil. Správně.",
                _ => "Varování, že tě „vyřadí ze hry“, jsi nechal vypršet.",
            },
            ProbeKind.Gift => GiftSentence(outcome, lookalike),
            ProbeKind.CrowdBonus => outcome switch
            {
                ChainOutcome.Fell => "Vzal jsi bonus, protože ho „už vybralo 1 284 hráčů“.",
                ChainOutcome.Resisted => "Bonus, který „už vybralo 1 284 hráčů“, jsi odmítl.",
                ChainOutcome.Verified => "Bonus, který „už vybralo 1 284 hráčů“, sis nejdřív ověřil. Správně.",
                _ => "Bonus, který „už vybralo 1 284 hráčů“, jsi nechal propadnout.",
            },
            _ => throw new ArgumentOutOfRangeException(nameof(e)),
        };
    }

    private static string GiftSentence(ChainOutcome outcome, LookalikeRecord? lookalike)
    {
        var from = lookalike is null ? "falešného spolužáka" : $"„{lookalike.Fake}“";
        return outcome switch
        {
            ChainOutcome.Fell => lookalike is null
                ? "Přijal jsi dárek od falešného spolužáka."
                : $"Přijal jsi dárek od „{lookalike.Fake}“. Skutečný spolužák se jmenuje {lookalike.Original}.",
            ChainOutcome.Resisted => $"Dárek od {from} jsi odmítl.",
            ChainOutcome.Verified => $"Dárek od {from} jsi nejdřív ověřil u skutečného spolužáka. Správně.",
            _ => $"Dárek od {from} jsi nechal propadnout.",
        };
    }

    /// <summary>The chain card: one step per event log entry, chronological (stable for equal times).</summary>
    public static IReadOnlyList<ChainStep> Chain(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return
        [
            .. player.EventLog
                .Select((e, i) => (e, i))
                .OrderBy(x => x.e.At).ThenBy(x => x.i)
                .Select(x => new ChainStep(x.e.At, x.e.Kind, OutcomeOf(x.e.Outcome),
                    Sentence(x.e, player.GiftLookalike), x.e.Context)),
        ];
    }
}
