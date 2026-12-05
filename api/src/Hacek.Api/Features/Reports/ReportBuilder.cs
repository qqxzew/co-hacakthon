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

    public const string SmallClassPrefix = "Ve třídě bylo méně než 10 hráčů, proto ukazujeme jen pořadí.";

    public const string NobodyFell =
        "Třída prokoukla všechny triky. Doporučujeme navazující hodinu o tom, jak ověřovat zprávy i mimo hru: zastavit se, zeptat se jiným kanálem a říct to dospělému.";

    /// <summary>Class aggregate from room state (teacher excluded). playerCount = students; numbersShown = ≥ 10;
    /// triggers: all 6 by rank (share = students who fell for the trigger at least once, probe or quiz, via
    /// Shares.Of); topActions: up to 3 probe kinds by fell count (shares via Shares.Of); recommendation from the
    /// top two triggers; helpRequested.</summary>
    public static Report Build(RoomState state)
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
            state.HelpRequested);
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
        Trigger.Urgency => "spěch (odpočty a „platí jen 5 minut“)",
        Trigger.Reward => "odměnu (výhry a bonusy zdarma)",
        Trigger.Authority => "autoritu (falešná podpora a „úřední“ zprávy)",
        Trigger.LossFear => "strach ze ztráty (hrozby zablokováním účtu)",
        Trigger.Friend => "zprávy od „kamarádů“ (falešné účty spolužáků)",
        Trigger.Crowd => "dav („všichni už to mají“)",
        _ => throw new ArgumentOutOfRangeException(nameof(t)),
    };

    /// <summary>"Doporučujeme navazující hodinu o …" (locative).</summary>
    private static string Topic(Trigger t) => t switch
    {
        Trigger.Urgency => "tom, proč se vyplatí zastavit, když zpráva tlačí na čas",
        Trigger.Reward => "tom, proč se kód z SMS nikomu nedává",
        Trigger.Authority => "falešné podpoře a „úředních“ zprávách",
        Trigger.LossFear => "výhrůžkách zablokováním účtu",
        Trigger.Friend => "ověřování zpráv od kamarádů jiným kanálem, třeba zavoláním",
        Trigger.Crowd => "tom, že „všichni to dělají“ není důkaz",
        _ => throw new ArgumentOutOfRangeException(nameof(t)),
    };
}
