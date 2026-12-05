using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hacek.Api.Infrastructure.Llm;
using Hacek.Api.Infrastructure.Vectors;

namespace Hacek.Api.Features.Check;

/// <summary>The vision model found no text on the image (and no text was sent): the endpoint answers 400,
/// so the UI never shows "nothing found" for an image it couldn't read.</summary>
public sealed class UnreadableImageException() : Exception("No text on the image.");

/// <summary>An uploaded image, already checked by magic bytes. Lives only for the request.</summary>
public sealed record CheckImage(ReadOnlyMemory<byte> Bytes, string MediaType);

/// <summary>
/// The AI check pipeline: (1) vision model transcribes the screenshot and describes the UI, (2) RAG top-k
/// from our research and articles, (3) chat model returns strict JSON → validated <see cref="CheckResult"/>
/// (one retry on invalid JSON), post-filtered so it never declares anything safe. Nothing is stored or logged.
/// </summary>
public sealed partial class CheckAnalyzer(ILlmClient llm, IVectorSearch search, ILogger<CheckAnalyzer> logger)
{
    public const int MaxFindings = 8;
    private const string FallbackExplanation = "Tohle se v podvodných zprávách objevuje často.";
    private const string FallbackVerify = "Zavolej odesílateli na číslo, které znáš, nebo otevři aplikaci sám, ne přes odkaz.";

    public async Task<CheckResult> AnalyzeAsync(string? text, CheckImage? image, CancellationToken ct)
    {
        var extracted = text?.Trim() ?? "";
        string? ui = null;
        if (image is not null)
        {
            var (imageText, imageUi) = await TranscribeAsync(image, ct);
            if (string.IsNullOrWhiteSpace(imageText) && string.IsNullOrWhiteSpace(extracted))
                throw new UnreadableImageException();
            ui = imageUi;
            extracted = string.IsNullOrWhiteSpace(extracted) ? imageText : $"{imageText}\n\n{extracted}".Trim();
        }

        if (string.IsNullOrWhiteSpace(extracted))
            return Build([], helpAlert: false, extracted);

        var hits = await search.SearchAsync(string.IsNullOrWhiteSpace(ui) ? extracted : $"{extracted}\n{ui}", VectorSearch.DefaultTopK, ct);
        var messages = new List<LlmMessage>
        {
            LlmMessage.System(CheckPrompts.Analysis),
            LlmMessage.User(CheckPrompts.AnalysisUser(hits, extracted, ui)),
        };

        for (var attempt = 1; ; attempt++)
        {
            var raw = await llm.ChatAsync(new LlmChatRequest(messages, LlmModelKind.Chat, MaxTokens: 1500, Temperature: 0.1, JsonMode: true), ct);
            if (TryParseAnalysis(raw, out var findings, out var helpAlert))
            {
                var allowedSlugs = search.ArticleSlugs;
                var validated = Validate(findings, extracted, allowedSlugs);
                return Build(validated, helpAlert || SafetyFilter.HasHelpSignals(extracted), extracted);
            }
            if (attempt >= 2)
            {
                logger.LogWarning("AI check: model returned invalid JSON twice");
                throw new LlmUnavailableException("Model returned invalid JSON.");
            }
            messages.Add(LlmMessage.Assistant(raw.Length > 2000 ? raw[..2000] : raw));
            messages.Add(LlmMessage.User(CheckPrompts.RetryInvalidJson));
        }
    }

    private async Task<(string Text, string? Ui)> TranscribeAsync(CheckImage image, CancellationToken ct)
    {
        var raw = await llm.ChatAsync(new LlmChatRequest(
        [
            LlmMessage.System(CheckPrompts.Vision),
            new LlmMessage(LlmRole.User, [LlmPart.FromText("Přepiš zprávu na obrázku."), LlmPart.FromImage(image.Bytes, image.MediaType)]),
        ], LlmModelKind.Vision, MaxTokens: 1500, Temperature: 0, JsonMode: true), ct);

        if (ExtractJson(raw) is { } json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var t = root.TryGetProperty("text", out var tv) && tv.ValueKind == JsonValueKind.String ? tv.GetString() ?? "" : "";
                var u = root.TryGetProperty("ui", out var uv) && uv.ValueKind == JsonValueKind.String ? uv.GetString() : null;
                return (t.Trim(), u);
            }
            catch (JsonException)
            {
            }
        }
        // Not JSON: treat the whole answer as the transcription.
        return (raw.Trim(), null);
    }

    public sealed record RawFinding(string? Quote, string? Trick, string? Explanation, string? HowToVerify, string? ArticleSlug);

    public static bool TryParseAnalysis(string raw, out List<RawFinding> findings, out bool helpAlert)
    {
        findings = [];
        helpAlert = false;
        if (ExtractJson(raw) is not { } json)
            return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("findings", out var list) || list.ValueKind != JsonValueKind.Array)
                return false;
            helpAlert = root.TryGetProperty("helpAlert", out var h) && h.ValueKind == JsonValueKind.True;
            foreach (var f in list.EnumerateArray())
            {
                if (f.ValueKind != JsonValueKind.Object)
                    continue;
                findings.Add(new RawFinding(Str(f, "quote"), Str(f, "trick"), Str(f, "explanation"), Str(f, "howToVerify"), Str(f, "articleSlug")));
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static List<CheckFinding> Validate(IEnumerable<RawFinding> raw, string extracted, IReadOnlySet<string> allowedSlugs)
    {
        var result = new List<CheckFinding>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in raw)
        {
            if (string.IsNullOrWhiteSpace(f.Quote))
                continue;
            var quote = LocateQuote(f.Quote.Trim().Trim('"', '„', '“', '”'), extracted);
            if (!seen.Add(quote))
                continue;
            var slug = f.ArticleSlug is { } s && allowedSlugs.Contains(s.Trim()) ? s.Trim() : null;
            result.Add(new CheckFinding(
                quote,
                ParseTrick(f.Trick),
                SafetyFilter.Sanitize(f.Explanation, FallbackExplanation, extracted),
                SafetyFilter.Sanitize(f.HowToVerify, FallbackVerify, extracted),
                slug));
            if (result.Count >= MaxFindings)
                break;
        }
        return result;
    }

    /// <summary>Returns the exact substring of <paramref name="text"/> the quote refers to (case and whitespace
    /// insensitive), so the frontend can highlight it. If the model paraphrased, the quote is kept as is.</summary>
    public static string LocateQuote(string quote, string text)
    {
        if (text.Contains(quote, StringComparison.Ordinal))
            return quote;
        var tokens = Whitespace().Split(quote.Trim()).Where(t => t.Length > 0).Select(Regex.Escape).ToArray();
        if (tokens.Length == 0)
            return quote;
        var pattern = string.Join(@"\s+", tokens);
        try
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
            return match.Success ? match.Value : quote;
        }
        catch (RegexMatchTimeoutException)
        {
            return quote;
        }
    }

    public static CheckTrick ParseTrick(string? value) => value?.Trim() switch
    {
        null or "" => CheckTrick.Other,
        var v when !char.IsDigit(v[0]) && Enum.TryParse<CheckTrick>(v.Replace("_", "").Replace("-", ""), ignoreCase: true, out var t) && Enum.IsDefined(t) => t,
        _ => CheckTrick.Other,
    };

    private static CheckResult Build(IReadOnlyList<CheckFinding> findings, bool helpAlert, string extracted) =>
        new($"chk-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}", findings, findings.Count == 0, helpAlert,
            extracted, CheckPrompts.Disclaimer);

    /// <summary>The JSON object in a model answer (tolerates ```json fences and text around it).</summary>
    public static string? ExtractJson(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : null;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
