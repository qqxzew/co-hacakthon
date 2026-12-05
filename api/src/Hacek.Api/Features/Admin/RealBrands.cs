using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Hacek.Api.Features.Admin;

/// <summary>
/// Real brand names that must never appear in content (hard rule 9: in-game brands are fake parodies).
/// Matching is whole-word (with Czech case endings), case-insensitive and diacritics-insensitive, so "VINTED",
/// "vinted-platby.cz", "na Instagramu" and "Ceska posta" all hit, while parodies such as "Revoluto",
/// "Zásilkárna" or "DPX" don't.
/// </summary>
public static class RealBrands
{
    /// <summary>
    /// Whole words after folding. Deliberately absent: "Signal" (folds to the Czech "signál"), "Seznam"
    /// (Czech "list"; "Seznam.cz" is listed instead), "Moneta" (Czech "coin"; "Moneta Money Bank" instead),
    /// "X" (single letter; "Twitter" instead). "Telegram" stays: the app is far likelier in scam content
    /// than the dated Czech noun. "VBucks" is absent: the seed parody domain "fortbite-vbucks.cz" (brands.json) uses it.
    /// </summary>
    public static readonly IReadOnlyList<string> Denylist =
    [
        "Vinted", "DPD", "Steam", "Instagram", "Discord", "Roblox", "Robux", "Fortnite", "V-Bucks",
        "WhatsApp", "Messenger", "Viber", "Telegram", "Revolut", "Zásilkovna", "Česká pošta", "PPL", "GLS",
        "Alza", "Facebook", "TikTok", "Snapchat", "Twitter", "YouTube", "Twitch", "Netflix", "Spotify",
        "PayPal", "Google", "Apple", "Microsoft", "Amazon", "eBay", "Temu", "Shein", "Allegro", "Bazoš",
        "Sbazar", "Seznam.cz", "Minecraft", "Brawl Stars", "Epic Games", "PlayStation", "Xbox", "Nintendo",
        "Visa", "Mastercard", "O2", "T-Mobile", "Vodafone", "ČSOB", "KB", "Komerční banka",
        "Česká spořitelna", "Raiffeisen", "Fio", "Air Bank", "Moneta Money Bank", "mBank", "UniCredit",
    ];

    /// <summary>Brands whose inflected stems collide with common Czech words (e.g. "Visa" → "visí").</summary>
    private static readonly HashSet<string> NoInflection = new(StringComparer.Ordinal) { "visa", "fio", "temu" };

    /// <summary>Czech case and possessive endings, folded (no diacritics): Instagramu, Discordem, Vintedovi,
    /// instagramový, na Alze, Fortnitu, České poště, …</summary>
    private const string Endings = "u|e|y|i|a|em|um|ou|ech|ach|am|ami|ich|ym|ymi|ych|ovi|ove|ova|ovy|ovu|ovou|ovych|ovym|ovymi|ovsky|ovska|ovske";

    private static readonly (string Name, Regex Pattern)[] Patterns = Denylist
        .Select(name => (name, new Regex(
            @"(?<![\p{L}\p{N}])" + string.Join(@"\s+", Fold(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(WordPattern)) + @"(?![\p{L}\p{N}])",
            RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250))))
        .ToArray();

    /// <summary>A folded word, plus Czech inflections for plain words of 4+ letters: the word with an optional
    /// ending, and for words ending in a/e/o the stem without that vowel plus an ending ("alza" → "alze", "alzou").
    /// Short or symbol-bearing names (KB, O2, PPL, V-Bucks, Seznam.cz) match exactly.</summary>
    private static string WordPattern(string word)
    {
        var exact = Regex.Escape(word);
        if (word.Length < 4 || !word.All(char.IsLetter) || NoInflection.Contains(word))
            return exact;
        var alternatives = $"{exact}(?:{Endings})?";
        if (word[^1] is 'a' or 'e' or 'o')
            alternatives += $"|{Regex.Escape(word[..^1])}(?:{Endings})";
        return $"(?:{alternatives})";
    }

    /// <summary>The real brand names found in <paramref name="text"/> (as listed in <see cref="Denylist"/>).</summary>
    public static IReadOnlyList<string> Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        var folded = Fold(text);
        List<string>? hits = null;
        foreach (var (name, pattern) in Patterns)
        {
            bool hit;
            try
            {
                hit = pattern.IsMatch(folded);
            }
            catch (RegexMatchTimeoutException)
            {
                hit = true; // fail closed: text the check can't finish is not published
            }
            if (hit)
                (hits ??= []).Add(name);
        }
        return hits ?? (IReadOnlyList<string>)[];
    }

    /// <summary>Lowercase, without diacritics ("Česká" → "ceska").</summary>
    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
