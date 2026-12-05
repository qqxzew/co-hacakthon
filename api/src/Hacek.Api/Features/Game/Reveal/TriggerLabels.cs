// Owner: reveal-report. Shared by the reveal and the report (Features/Reports).
// Tricks are named as tricks, never as the kid's emotion or fault.

namespace Hacek.Api.Features.Game.Reveal;

public static class TriggerLabels
{
    public const string MainTrickPrefix = "Nachytal tě trik: ";

    /// <summary>Report label: Spěch, Odměna / výhra, Autorita, Strach ze ztráty, Kamarád, Dav.</summary>
    public static string Label(Trigger trigger) => trigger switch
    {
        Trigger.Urgency => "Spěch",
        Trigger.Reward => "Odměna / výhra",
        Trigger.Authority => "Autorita",
        Trigger.LossFear => "Strach ze ztráty",
        Trigger.Friend => "Kamarád",
        Trigger.Crowd => "Dav",
        _ => throw new ArgumentOutOfRangeException(nameof(trigger)),
    };

    /// <summary>"Nachytal tě trik: {short trick name in lower case}", e.g. "Nachytal tě trik: strach ze ztráty".</summary>
    public static string MainTrickLabel(Trigger trigger) => MainTrickPrefix + TrickName(trigger);

    /// <summary>Short lower-case trick name for running text (reveal-player.json: reward → "odměna").</summary>
    public static string TrickName(Trigger trigger) => trigger switch
    {
        Trigger.Urgency => "spěch",
        Trigger.Reward => "odměna",
        Trigger.Authority => "autorita",
        Trigger.LossFear => "strach ze ztráty",
        Trigger.Friend => "kamarád",
        Trigger.Crowd => "dav",
        _ => throw new ArgumentOutOfRangeException(nameof(trigger)),
    };

    /// <summary>Class counter label per probe kind for players who fell ("40 % třídy …"), e.g. smsCode →
    /// "Dalo kód z SMS".</summary>
    public static string CounterLabel(ProbeKind kind) => kind switch
    {
        ProbeKind.PhotoUpload => "Chtělo nahrát svou fotku",
        ProbeKind.SmsCode => "Dalo kód z SMS",
        ProbeKind.Boost => "Kliklo na „BOOST ×3“ z cizí adresy",
        ProbeKind.SupportRestore => "„Obnovilo“ body u falešné podpory",
        ProbeKind.AccountRisk => "Kliklo na varování o zablokování účtu",
        ProbeKind.Gift => "Přijalo dárek od falešného spolužáka",
        ProbeKind.CrowdBonus => "Vzalo bonus, protože „ho už mají všichni“",
        ProbeKind.Lag => "Přihlásilo se při „výpadku“",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Report action label per probe kind (teacher-facing, plural), e.g. smsCode → "Dali kód z SMS".</summary>
    public static string ActionLabel(ProbeKind kind) => kind switch
    {
        ProbeKind.PhotoUpload => "Chtěli nahrát svou fotku",
        ProbeKind.SmsCode => "Dali kód z SMS",
        ProbeKind.Boost => "Klikli na „BOOST ×3“ z cizí adresy",
        ProbeKind.SupportRestore => "„Obnovili“ body u falešné podpory",
        ProbeKind.AccountRisk => "Klikli na varování o zablokování účtu",
        ProbeKind.Gift => "Přijali dárek od falešného spolužáka",
        ProbeKind.CrowdBonus => "Vzali bonus, protože „ho už mají všichni“",
        ProbeKind.Lag => "Přihlásili se při „výpadku“",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
