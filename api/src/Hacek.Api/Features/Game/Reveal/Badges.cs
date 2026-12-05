// Owner: reveal-report. Ids from content/avatars.json cosmetics.

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Reveal;

public static class Badges
{
    public const string DetectiveHat = "detectiveHat";
    public const string GoldenLens = "goldenLens";
    public const string ShieldPin = "shieldPin";
    public const string CleanSheet = "cleanSheet";

    /// <summary>Every badge id this module can award (all present in content/avatars.json).</summary>
    public static readonly IReadOnlyList<string> All = [DetectiveHat, GoldenLens, ShieldPin, CleanSheet];

    /// <summary>detectiveHat: ≥ 1 resisted/verified probe · goldenLens: ≥ 3 · shieldPin: a probe verified via Ask ·
    /// cleanSheet: ≥ 1 probe and none Fell (hero). Order as listed.</summary>
    public static IReadOnlyList<string> For(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);
        var badges = new List<string>(4);
        var defended = PlayerFacts.ProbesDefended(player);
        if (defended >= 1)
            badges.Add(DetectiveHat);
        if (defended >= 3)
            badges.Add(GoldenLens);
        if (player.EventLog.Exists(e => e.ViaAsk && e.Outcome == Outcome.Verified))
            badges.Add(ShieldPin);
        if (PlayerFacts.HadProbe(player) && PlayerFacts.ProbesFell(player) == 0)
            badges.Add(CleanSheet);
        return badges;
    }

    /// <summary>The hero badge shown on the projector: cleanSheet, else goldenLens, else null (not a hero).</summary>
    public static string? HeroBadge(IReadOnlyList<string> badges) =>
        badges.Contains(CleanSheet) ? CleanSheet : badges.Contains(GoldenLens) ? GoldenLens : null;
}
