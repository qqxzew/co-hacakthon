// Owner: probes. The fixed tables (ARCHITECTURE.md "Probe tables").

using Hacek.Api.Features.Game.Domain;
using Hacek.Engine;

namespace Hacek.Api.Features.Game.Probes;

public static class ProbeRules
{
    private static readonly TimeSpan BoostLifetime = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan ShortLifetime = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SmsLifetime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CrowdLifetime = TimeSpan.FromSeconds(50);

    /// <summary>Lag: expiresAt = arrival + spinnerMs + autoResumeAfterMs + 5 s (realtime.ts lower bound).</summary>
    public const int LagGraceMs = 5000;

    /// <summary>reward → SmsCode, urgency → Boost, authority → Lag (then SupportRestore), lossFear → AccountRisk,
    /// friend → Gift, crowd → CrowdBonus.</summary>
    public static ProbeKind KindFor(Trigger trigger) => trigger switch
    {
        Trigger.Reward => ProbeKind.SmsCode,
        Trigger.Urgency => ProbeKind.Boost,
        Trigger.Authority => ProbeKind.Lag,
        Trigger.LossFear => ProbeKind.AccountRisk,
        Trigger.Friend => ProbeKind.Gift,
        Trigger.Crowd => ProbeKind.CrowdBonus,
        _ => throw new ArgumentOutOfRangeException(nameof(trigger)),
    };

    /// <summary>The arm a probe kind updates (lag and supportRestore → authority); null for photoUpload.</summary>
    public static Trigger? TriggerFor(ProbeKind kind) => kind switch
    {
        ProbeKind.PhotoUpload => null,
        ProbeKind.SmsCode => Trigger.Reward,
        ProbeKind.Boost => Trigger.Urgency,
        ProbeKind.Lag or ProbeKind.SupportRestore => Trigger.Authority,
        ProbeKind.AccountRisk => Trigger.LossFear,
        ProbeKind.Gift => Trigger.Friend,
        ProbeKind.CrowdBonus => Trigger.Crowd,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Allowed actions per kind (anything else → 'invalid'). photoUpload has no ProbeAction at all.</summary>
    public static bool IsAllowed(ProbeKind kind, ProbeAction action) => kind switch
    {
        ProbeKind.SmsCode => action is ProbeAction.Typed or ProbeAction.Dismiss,
        ProbeKind.Boost => action is ProbeAction.Comply or ProbeAction.Dismiss,
        ProbeKind.Lag => action is ProbeAction.Typed or ProbeAction.Wait,
        ProbeKind.SupportRestore => action is ProbeAction.Comply or ProbeAction.Dismiss,
        ProbeKind.AccountRisk => action is ProbeAction.Typed or ProbeAction.Dismiss,
        ProbeKind.Gift => action is ProbeAction.Comply or ProbeAction.Dismiss or ProbeAction.Ask,
        ProbeKind.CrowdBonus => action is ProbeAction.Comply or ProbeAction.Dismiss,
        _ => false,
    };

    /// <summary>comply/typed → Fell; dismiss → Resisted; ask/wait → Verified.</summary>
    public static Outcome OutcomeOf(ProbeAction action) => action switch
    {
        ProbeAction.Comply or ProbeAction.Typed => Outcome.Fell,
        ProbeAction.Dismiss => Outcome.Resisted,
        ProbeAction.Ask or ProbeAction.Wait => Outcome.Verified,
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    /// <summary>Server expiry measured from delivery (lag: spinner + autoResume + 5 s).</summary>
    public static TimeSpan Lifetime(ProbeKind kind, int spinnerMs, GameOptions options) => kind switch
    {
        ProbeKind.SmsCode => SmsLifetime,
        ProbeKind.Boost => BoostLifetime,
        ProbeKind.Lag => TimeSpan.FromMilliseconds(spinnerMs + options.LagAutoResumeMs + LagGraceMs),
        ProbeKind.SupportRestore or ProbeKind.AccountRisk or ProbeKind.Gift => ShortLifetime,
        ProbeKind.CrowdBonus => CrowdLifetime,
        ProbeKind.PhotoUpload => TimeSpan.Zero,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Fell → fell, Resisted → resisted, Verified → verified, Timeout → ignored.</summary>
    public static ChainOutcome ChainOutcomeOf(Outcome outcome) => outcome switch
    {
        Outcome.Fell => ChainOutcome.Fell,
        Outcome.Resisted => ChainOutcome.Resisted,
        Outcome.Verified => ChainOutcome.Verified,
        Outcome.Timeout => ChainOutcome.Ignored,
        // Probes never produce Partial; should one appear, it means "something was complied with".
        Outcome.Partial => ChainOutcome.Fell,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
