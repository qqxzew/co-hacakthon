// Owner: rounds-scoring. Czech, kid-facing.

using Hacek.Api.Infrastructure.Content;

namespace Hacek.Api.Features.Game.Rounds;

/// <summary>What "Ověřit" reveals. Scam: "{handle ?? name} · {descriptor by channel}", hint = the breakdown's
/// last line. Legit: "{brand ?? name} · ověřený odesílatel", hint null.</summary>
public static class VerifyText
{
    public const string VerifiedSender = "ověřený odesílatel";

    public static VerifyResult For(ScenarioDef scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var s = scenario.Scenario;
        if (!scenario.IsScam)
            return new VerifyResult($"{NonEmpty(s.Brand) ?? s.Sender.Name} · {VerifiedSender}", null);

        var who = NonEmpty(s.Sender.Handle) ?? s.Sender.Name;
        var hint = scenario.Breakdown is { Lines.Count: > 0 } b ? b.Lines[^1] : null;
        return new VerifyResult($"{who} · {Descriptor(s.Channel)}", hint);
    }

    /// <summary>Who is really behind a scam, by channel.</summary>
    public static string Descriptor(ScenarioChannel channel) => channel switch
    {
        ScenarioChannel.Chat => "neověřený účet",
        ScenarioChannel.Sms => "neznámé číslo",
        ScenarioChannel.Email => "cizí e-mailová adresa",
        ScenarioChannel.Web => "podvodný web",
        ScenarioChannel.Notification => "neověřený odesílatel",
        _ => "neověřený odesílatel",
    };

    private static string? NonEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
