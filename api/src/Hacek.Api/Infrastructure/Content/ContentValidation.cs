// Owner: content. Semantic checks of the seed beyond the JSON shape. Scenario/article/stat rules are the
// admin ContentValidator's (flag zones exist, brand from brands.json, no real brand names, options...), so
// seed and admin edits obey the same rules; brands, avatars, news and FAQ have their own checks here.

using System.Text.RegularExpressions;
using Hacek.Api.Features.Admin;

namespace Hacek.Api.Infrastructure.Content;

public enum ContentKind { Brand, Avatar, Scenario, Article, Stat, News, Faq }

/// <summary>One problem with one seed item. Messages describe content, never people.</summary>
public sealed record ContentIssue(ContentKind Kind, string Id, string Field, string Message)
{
    public override string ToString() => $"{Kind} '{Id}' {Field}: {Message}";
}

/// <summary>The outcome of <see cref="ContentValidation.Validate"/>.</summary>
public sealed class ContentReport
{
    private readonly HashSet<(ContentKind, string)> _invalid;

    public ContentReport(IReadOnlyList<ContentIssue> issues)
    {
        Issues = issues;
        _invalid = [.. issues.Select(i => (i.Kind, i.Id))];
    }

    public IReadOnlyList<ContentIssue> Issues { get; }

    public bool IsValid(ContentKind kind, string id) => !_invalid.Contains((kind, id));
}

public static partial class ContentValidation
{
    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex IdPattern();

    /// <summary>Checks every item (approved or not). An item with an issue must not reach the game or the
    /// portal; a duplicated id makes every copy unusable (which one was meant is unknown).</summary>
    public static ContentReport Validate(ContentSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        var issues = new List<ContentIssue>();

        // Brands first: scenarios and articles may only use the names of valid brands.
        var brandIds = new HashSet<string>(StringComparer.Ordinal);
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var brand in seed.Brands)
        {
            var add = Adder(issues, ContentKind.Brand, brand.Id);
            CheckId(add, brand.Id);
            if (!brandIds.Add(brand.Id))
                add("id", "Duplicate brand id.");
            if (string.IsNullOrWhiteSpace(brand.Name))
                add("name", "Brand needs a name.");
            else if (!seenNames.Add(brand.Name))
                add("name", "Duplicate brand name.");
            if (string.IsNullOrWhiteSpace(brand.Domain))
                add("domain", "Brand needs a domain.");
            if (brand.FakeDomains.Count == 0)
                add("fakeDomains", "Brand needs at least one fake domain (domain rounds).");
            foreach (var (field, text) in BrandTexts(brand))
                foreach (var hit in RealBrands.Find(text))
                    add(field, $"Real brand name '{hit}' is not allowed.");
        }
        var validBrands = new ContentReport(issues);
        var brandNames = seed.Brands
            .Where(b => validBrands.IsValid(ContentKind.Brand, b.Id) && !string.IsNullOrWhiteSpace(b.Name))
            .Select(b => b.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var avatarIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (id, label) in seed.Avatars.Skins.Select(s => (s.Id, s.Label))
                     .Concat(seed.Avatars.Animals.Select(a => (a.Id, a.Label)))
                     .Concat(seed.Avatars.Cosmetics.Select(c => (c.Id, c.Label))))
        {
            var add = Adder(issues, ContentKind.Avatar, id);
            CheckId(add, id);
            if (!avatarIds.Add(id))
                add("id", "Duplicate avatar/cosmetic id.");
            if (string.IsNullOrWhiteSpace(label))
                add("label", "Label must not be empty.");
        }
        if (!seed.Avatars.Skins.Any(s => s.Default))
            issues.Add(new ContentIssue(ContentKind.Avatar, "skins", "default", "At least one default skin is required."));

        var scenarioIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var scenario in seed.Scenarios)
        {
            var add = Adder(issues, ContentKind.Scenario, scenario.Id);
            if (!scenarioIds.Add(scenario.Id))
                add("id", "Duplicate scenario id.");
            AddAll(add, ContentValidator.CheckScenario(scenario, brandNames));
        }

        var slugs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var article in seed.Articles.Select(a => a.File))
        {
            var add = Adder(issues, ContentKind.Article, article.Slug);
            if (!slugs.Add(article.Slug))
                add("slug", "Duplicate article slug.");
            AddAll(add, ContentValidator.CheckArticle(article, brandNames));
        }

        var statIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stat in seed.Stats)
        {
            var add = Adder(issues, ContentKind.Stat, stat.Id);
            if (!statIds.Add(stat.Id))
                add("id", "Duplicate stat id.");
            AddAll(add, ContentValidator.CheckStat(stat));
        }

        // News and FAQ are factual portal texts about real cases: they may name real services, so the
        // real-brand denylist (a rule for in-game content) does not apply to them.
        var newsIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var news in seed.News)
        {
            var add = Adder(issues, ContentKind.News, news.Id);
            CheckId(add, news.Id);
            if (!newsIds.Add(news.Id))
                add("id", "Duplicate news id.");
            Required(add, "title", news.Title);
            Required(add, "summary", news.Summary);
            Required(add, "sourceName", news.SourceName);
            CheckUrl(add, "sourceUrl", news.SourceUrl);
        }

        var faqIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var faq in seed.Faq)
        {
            var add = Adder(issues, ContentKind.Faq, faq.Id);
            CheckId(add, faq.Id);
            if (!faqIds.Add(faq.Id))
                add("id", "Duplicate FAQ id.");
            Required(add, "question", faq.Question);
            Required(add, "answer", faq.Answer);
        }

        return new ContentReport(issues);
    }

    /// <summary>Everything a kid can see of a brand. Not <c>parodyOf</c>: an internal generic description
    /// ("messenger", "game store") that legitimately uses common words some real brands are named after.</summary>
    private static IEnumerable<(string Field, string? Text)> BrandTexts(BrandDef brand)
    {
        yield return ("name", brand.Name);
        yield return ("domain", brand.Domain);
        yield return ("currency", brand.Currency);
        yield return ("premium", brand.Premium);
        for (var i = 0; i < brand.FakeDomains.Count; i++)
            yield return ($"fakeDomains[{i}]", brand.FakeDomains[i]);
    }

    private static Action<string, string> Adder(List<ContentIssue> issues, ContentKind kind, string? id) =>
        (field, message) => issues.Add(new ContentIssue(kind, id ?? "", field, message));

    private static void AddAll(Action<string, string> add, ContentErrors errors)
    {
        foreach (var (field, messages) in errors.Errors)
            foreach (var message in messages)
                add(field, message);
    }

    private static void CheckId(Action<string, string> add, string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > ContentValidator.MaxIdLength || !IdPattern().IsMatch(id))
            add("id", "Id must match ^[A-Za-z0-9_-]+$ (max 64 chars).");
    }

    private static void Required(Action<string, string> add, string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            add(field, "Must not be empty.");
    }

    private static void CheckUrl(Action<string, string> add, string field, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            add(field, "Must be an absolute http(s) URL.");
    }
}
