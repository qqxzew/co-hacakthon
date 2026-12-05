// Owner: reveal-report. Pure. Semantics: ARCHITECTURE.md "Report".
// Class aggregates only (root CLAUDE.md rule 7): no names, shares only via Shares.Of (null below 10 students).

using Hacek.Api.Features.Game;
using Hacek.Api.Features.Game.Domain;
using Hacek.Api.Features.Game.Reveal;

namespace Hacek.Api.Features.Reports;

public static class ReportBuilder
{
    /// <summary>Report.topActions: at most this many probe kinds.</summary>
    public const int MaxActions = 3;

    public const string SmallClassPrefix = "Hrálo méně než 10 žáků, proto zpráva ukazuje jen pořadí bez procent.";

    public const string NobodyFell =
        "Ve hře nikdo nenaletěl na žádný trik. Na navazující hodinu doporučujeme pravidlo Policie ČR Zastav – Zavěs – Zkontroluj (3Z).";

    /// <summary>Class aggregate from room state (teacher excluded). playerCount = students; numbersShown = ≥ 10;
    /// triggers: all 6 by rank (share = students who fell for the trigger at least once, probe or quiz, via
    /// Shares.Of); topActions: up to 3 probe kinds by fell count (shares via Shares.Of); recommendation from the
    /// top two triggers; helpRequested; endedAt = state.EndedAt, or <paramref name="now"/> while the lesson still runs
    /// (a report fetched in reveal/warm).</summary>
    public static Report Build(RoomState state, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        var students = state.Students().ToList();
        var n = students.Count;

        // All 6 triggers: fell count desc, ties in arm (contract) order; ranks are positions 1..6.
        var triggerCounts = Enum.GetValues<Trigger>()
            .Select(t => (trigger: t, fell: students.Count(s => PlayerFacts.FellFor(s, t))))
            .OrderByDescending(x => x.fell).ThenBy(x => x.trigger)
            .ToList();
        var triggers = triggerCounts
            .Select((x, i) => new ReportTrigger(x.trigger, TriggerLabels.Label(x.trigger), i + 1, Shares.Of(x.fell, n)))
            .ToList();

        // Probe kinds at least one student fell for, by count desc, ties in kind order.
        var actions = Enum.GetValues<ProbeKind>()
            .Select(k => (kind: k, fell: students.Count(s => PlayerFacts.FellFor(s, k))))
            .Where(x => x.fell > 0)
            .OrderByDescending(x => x.fell).ThenBy(x => x.kind)
            .Take(MaxActions)
            .Select((x, i) => new ReportAction(TriggerLabels.ActionLabel(x.kind), i + 1, Shares.Of(x.fell, n)))
            .ToList();

        var top = triggerCounts.Where(x => x.fell > 0).Take(2).Select(x => x.trigger).ToList();

        return new Report(
            n,
            n >= Shares.MinPlayers,
            triggers,
            actions,
            Recommendation(top, n >= Shares.MinPlayers),
            state.HelpRequested,
            state.EndedAt ?? now);
    }

    /// <summary>Fixed Czech template from the top (at most two) triggers that anyone fell for.</summary>
    public static string Recommendation(IReadOnlyList<Trigger> top, bool numbersShown)
    {
        ArgumentNullException.ThrowIfNull(top);
        var prefix = numbersShown ? "" : SmallClassPrefix + " ";
        return top.Count switch
        {
            0 => prefix + NobodyFell,
            1 => $"{prefix}Třída nejvíc reaguje na {ReactsTo(top[0])}. Doporučujeme navazující hodinu o {Topic(top[0])}.",
            _ => $"{prefix}Třída nejvíc reaguje na {ReactsTo(top[0])} a na {ReactsTo(top[1])}. " +
                 $"Doporučujeme navazující hodinu o {Topic(top[0])} a o {Topic(top[1])}.",
        };
    }

    /// <summary>"Třída nejvíc reaguje na …" (accusative, with the in-game example).</summary>
    private static string ReactsTo(Trigger t) => t switch
    {
        Trigger.Urgency => "spěch (odpočty a lhůty typu „do 2 minut“)",
        Trigger.Reward => "odměnu (výhry a bonusy zdarma)",
        Trigger.Authority => "autoritu (falešná podpora a „úřední“ zprávy)",
        Trigger.LossFear => "strach ze ztráty (hrozba, že přijdou o účet nebo body)",
        Trigger.Friend => "zprávy od „kamarádů“ (falešné účty spolužáků)",
        Trigger.Crowd => "dav (tvrzení, že to už udělali ostatní)",
        _ => throw new ArgumentOutOfRangeException(nameof(t)),
    };

    /// <summary>"Doporučujeme navazující hodinu o …" (locative).</summary>
    private static string Topic(Trigger t) => t switch
    {
        Trigger.Urgency => "pravidle Policie ČR Zastav – Zavěs – Zkontroluj (3Z)",
        Trigger.Reward => "tom, proč se kód z SMS nikomu nedává, ani za výhru",
        Trigger.Authority => "falešné podpoře a „úředních“ zprávách",
        Trigger.LossFear => "výhrůžkách zablokováním účtu",
        Trigger.Friend => "ověřování zpráv od kamarádů jiným kanálem, třeba zavoláním",
        Trigger.Crowd => "tom, proč počet lidí, kteří už něco udělali, nic nedokazuje",
        _ => throw new ArgumentOutOfRangeException(nameof(t)),
    };
}
