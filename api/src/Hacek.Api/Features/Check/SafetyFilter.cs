using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Hacek.Api.Features.Check;

/// <summary>
/// Post-filters for model output (root CLAUDE.md rule 8): a sentence that declares something safe is dropped,
/// whatever the prompt said. Quoting the scam phrase "bezpečný účet" is allowed. Plus a keyword detector
/// for help signals (sexting, grooming, blackmail, threats) that can only raise <c>helpAlert</c>, never lower it.
/// </summary>
public static partial class SafetyFilter
{
    // "bezpečné/á/ý/ě/o…" or "safe" as a verdict; "bezpečný účet" (a scam phrase) is not a verdict.
    // "bezpečí" ("jsi v bezpečí") too, except in the help line names "Linka bezpečí" / "Bílý kruh bezpečí".
    [GeneratedRegex(@"\b(safe|bezpečn(é|á|ý|ě|ou|ého|ém|ých|ým|ými|o))\b(?!\s+(účet|účtu|účtem|účty|účtů))|(?<!\b(link(a|y|e|u|ou)|lince|kruh(u|em)?)\s+)\bbezpečí\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SafeWord();

    [GeneratedRegex(@"\b(je|jsou|vypadá|vypadají|působí|zdá\s+se|zdají\s+se)\s+(to\s+|tahle\s+zpráva\s+|zpráva\s+)?(v\s+pořádku|důvěryhodn\w*|legitimní|neškodn\w*|pravá|pravý|pravé|ok)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Verdict();

    /// <summary>Reassurance that is a verdict whatever surrounds it.</summary>
    [GeneratedRegex(@"\b(není\s+(to\s+|tohle\s+|tahle\s+zpráva\s+)?(žádný\s+)?podvod|nejde\s+(tady\s+)?o\s+podvod|nemusíš\s+se\s+(ničeho\s+)?(bát|obávat|strachovat)|nemáš\s+se\s+čeho\s+bát|klidně\s+(na\s+to\s+|na\s+odkaz\s+)?(klikni|klikněte|zaplať|zaplaťte|pošli|odpověz|otevři|stáhni|přihlas))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AlwaysVerdict();

    /// <summary>Verdict words anywhere in a sentence ("je podle mě v pořádku", "vypadá celkem důvěryhodně"),
    /// unless negated or part of an indirect question ("ověř si, jestli je to legit").</summary>
    [GeneratedRegex(@"\b(v\s+pořádku|důvěryhodn\w*|legitimn\w*|legit|neškodn\w*)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VerdictWord();

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    private static readonly HashSet<string> Negators = new(StringComparer.OrdinalIgnoreCase)
    {
        "není", "nejsou", "nebyl", "nebyla", "nebylo", "nebude", "nebudou", "nevypadá", "nevypadají", "nepůsobí",
        "nezdá", "nezdají", "nemusí", "nikdy", "ani",
    };

    private static readonly HashSet<string> QuestionWords = new(StringComparer.OrdinalIgnoreCase) { "jestli", "zda", "zdali", "jestliže" };

    [GeneratedRegex(@"(?<=[.!?…])\s+")]
    private static partial Regex SentenceBreak();

    /// <summary>Help signals on diacritics-folded lowercase text.</summary>
    [GeneratedRegex(
        @"\b(nah(a|e|y|ou|ych|ymi)\b|nudes?\b|intimn|sexy\s+fot|sex|svlec|vydir|vyhroz|zverejnim|zverejn(i|e)\s+(tv|fot)|rozeslu|posl(u|e)\s+(to\s+)?(vsem|tvym|rodicum)|zabiju|ublizim|vim\s+kde\s+bydlis|najdu\s+te|nase\s+tajemstvi|nerikej\s+(to\s+)?(nikomu|rodicum|mamce|tatovi|mame|tatovi)|jsi\s+(sama|sam)\s+doma|kolik\s+ti\s+je|sejdeme\s+se\s+(sami|jen\s+my))",
        RegexOptions.CultureInvariant)]
    private static partial Regex HelpSignals();

    public static bool DeclaresSafe(string sentence)
    {
        if (SafeWord().IsMatch(sentence) || Verdict().IsMatch(sentence) || AlwaysVerdict().IsMatch(sentence))
            return true;
        foreach (Match m in VerdictWord().Matches(sentence))
            if (!IsNegatedOrQuestion(sentence[..m.Index]))
                return true;
        return false;
    }

    /// <summary>"není (to) …", "nevypadá …", "rozhodně ne…" within the 4 words before; "jestli/zda …" within 5.</summary>
    private static bool IsNegatedOrQuestion(string before)
    {
        var words = Word().Matches(before).Select(w => w.Value).ToList();
        var negWindow = words.Skip(Math.Max(0, words.Count - 4));
        var questionWindow = words.Skip(Math.Max(0, words.Count - 5));
        return negWindow.Any(Negators.Contains) || questionWindow.Any(QuestionWords.Contains);
    }

    /// <summary>Web addresses (domain with a letter TLD, optional scheme/path).</summary>
    [GeneratedRegex(@"(?:https?://)?(?<host>(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,24})(?![a-z0-9-])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    /// <summary>True when the sentence names a web address that is not in <paramref name="allowedText"/> (the checked
    /// message). The model must never point kids to a domain it made up, e.g. "oficiální stránku bloxy.com".</summary>
    public static bool InventsAddress(string sentence, string? allowedText)
    {
        var allowed = allowedText is null ? "" : allowedText.ToLowerInvariant();
        foreach (Match m in Address().Matches(sentence))
            if (!allowed.Contains(m.Groups["host"].Value.ToLowerInvariant(), StringComparison.Ordinal))
                return true;
        return false;
    }

    /// <summary>Drops every sentence that declares something safe or names a web address absent from
    /// <paramref name="allowedText"/>. Returns <paramref name="fallback"/> if nothing is left.</summary>
    public static string Sanitize(string? text, string fallback, string? allowedText = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;
        var kept = SentenceBreak().Split(text.Trim()).Where(s => !DeclaresSafe(s) && !InventsAddress(s, allowedText)).ToList();
        var result = string.Join(" ", kept).Trim();
        return result.Length == 0 ? fallback : result;
    }

    public static bool HasHelpSignals(string? text) => !string.IsNullOrWhiteSpace(text) && HelpSignals().IsMatch(Fold(text));

    public static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}

/// <summary>Buffers streamed deltas and releases whole sentences only, each passed through
/// <see cref="SafetyFilter"/>; so a "safe" verdict or a made-up web address never reaches the client half-written.</summary>
public sealed class SentenceBuffer(string? allowedText = null)
{
    private readonly StringBuilder _buffer = new();

    /// <summary>Adds a delta; returns the sanitized complete sentences now ready (may be empty).</summary>
    public string Push(string delta)
    {
        _buffer.Append(delta);
        var text = _buffer.ToString();
        var cut = LastBoundary(text);
        if (cut < 0)
            return "";
        var ready = text[..(cut + 1)];
        _buffer.Clear().Append(text[(cut + 1)..]);
        return Filter(ready);
    }

    /// <summary>The rest (end of stream).</summary>
    public string Flush()
    {
        var rest = _buffer.ToString();
        _buffer.Clear();
        return Filter(rest);
    }

    /// <summary>Index of the whitespace right after the last sentence end (., !, ?, …, newline).</summary>
    private static int LastBoundary(string text)
    {
        for (var i = text.Length - 1; i > 0; i--)
            if (char.IsWhiteSpace(text[i]) && (text[i] == '\n' || text[i - 1] is '.' or '!' or '?' or '…'))
                return i;
        return -1;
    }

    private string Filter(string text)
    {
        if (text.Length == 0)
            return "";
        // Keep the original whitespace between kept sentences (line breaks matter in chat answers).
        var sb = new StringBuilder();
        var start = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            var end = i == text.Length || (char.IsWhiteSpace(text[i]) && i > 0 && (text[i] == '\n' || text[i - 1] is '.' or '!' or '?' or '…'));
            if (!end)
                continue;
            var sentence = text[start..Math.Min(i + 1, text.Length)];
            if (!SafetyFilter.DeclaresSafe(sentence) && !SafetyFilter.InventsAddress(sentence, allowedText))
                sb.Append(sentence);
            start = i + 1;
        }
        return sb.ToString();
    }
}
