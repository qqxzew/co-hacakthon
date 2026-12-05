// Owner: reveal-report. Discrete facts about one player's probes and quiz log, shared by the reveal and the
// report. Pure reads of PlayerState; never written anywhere.

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Reveal;

public static class PlayerFacts
{
    /// <summary>The photo tile counts as a fall even if no event log entry was written for it.</summary>
    private static bool PhotoFell(PlayerState p) =>
        p.PhotoClicked || p.EventLog.Exists(e => e.Kind == ProbeKind.PhotoUpload && e.Outcome == Outcome.Fell);

    /// <summary>Probes the player fell for (photo tile included, counted once).</summary>
    public static int ProbesFell(PlayerState p)
    {
        var fell = p.EventLog.Count(e => e.Kind != ProbeKind.PhotoUpload && e.Outcome == Outcome.Fell);
        return fell + (PhotoFell(p) ? 1 : 0);
    }

    /// <summary>Resisted + verified probes (the ones that earn BonusPerProbe and badges).</summary>
    public static int ProbesDefended(PlayerState p) =>
        p.EventLog.Count(e => e.Outcome is Outcome.Resisted or Outcome.Verified);

    /// <summary>The player has at least one probe experience on record (any outcome, or the photo click).</summary>
    public static bool HadProbe(PlayerState p) => p.EventLog.Count > 0 || p.PhotoClicked;

    /// <summary>Was this probe kind shown to the player at least once (photo: only when clicked).</summary>
    public static bool Saw(PlayerState p, ProbeKind kind) =>
        kind == ProbeKind.PhotoUpload ? PhotoFell(p) : p.EventLog.Exists(e => e.Kind == kind);

    /// <summary>Fell for this probe kind at least once.</summary>
    public static bool FellFor(PlayerState p, ProbeKind kind) =>
        kind == ProbeKind.PhotoUpload
            ? PhotoFell(p)
            : p.EventLog.Exists(e => e.Kind == kind && e.Outcome == Outcome.Fell);

    /// <summary>Fell for this trigger at least once, in a probe or in a graded quiz round.</summary>
    public static bool FellFor(PlayerState p, Trigger trigger) =>
        p.EventLog.Exists(e => e.Trigger == trigger && e.Outcome == Outcome.Fell)
        || p.QuizLog.Exists(q => q.Trigger == trigger && q.Outcome == Outcome.Fell);

    /// <summary>Fell at least once anywhere (probe, photo tile or quiz).</summary>
    public static bool FellAnywhere(PlayerState p) =>
        ProbesFell(p) > 0 || p.QuizLog.Exists(q => q.Outcome == Outcome.Fell);
}
