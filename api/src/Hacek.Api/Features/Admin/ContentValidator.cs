using System.Text.RegularExpressions;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Http;
using Hacek.Database;

namespace Hacek.Api.Features.Admin;

/// <summary>
/// Validates admin content beyond the JSON shape (which strict deserialization already enforces):
/// openapi ScenarioInput/ArticleInput/Stat rules, the brand list and the real-brand denylist.
/// The rules themselves are static and pure (<see cref="CheckScenario"/> …)
/// so tests can call them without a database.
/// </summary>
public sealed partial class ContentValidator(HacekDbContext db, IBrandCatalog brands)
{
    public const int MaxIdLength = 64;
    public const int MaxSlugLength = 128;

    // Length caps (well above the seed content's longest values) so one field can't bloat the game payload.
    public const int MaxNameLength = 80;
    public const int MaxZoneTextLength = 1000;
    public const int MaxOptionTextLength = 300;
    public const int MaxLineLength = 300;
    public const int MaxTitleLength = 160;
    public const int MaxLeadLength = 600;
    public const int MaxListItemLength = 400;
    public const int MaxRealCaseLength = 1500;
    public const int MaxStatValueLength = 40;
    public const int MaxStatLabelLength = 300;
    public const int MaxUrlLength = 2048;
    public const int MaxItems = 30;
    public const int MaxPartsPerItem = 20;
    public const int MaxOptions = 6;
    public const int MaxListItems = 10;

    /// <summary>A legit message is only played as a blitz "ok" card or a var round with no stop (openapi
    /// ScenarioInput.isScam); tapFlag without flags or a liveChat/bet/team round without a trick is unanswerable.</summary>
    private static readonly ScenarioKind[] LegitKinds = [ScenarioKind.Blitz, ScenarioKind.Var];

    private static readonly ScenarioKind[] KindsWithOptions = [ScenarioKind.LiveChat, ScenarioKind.Bet, ScenarioKind.Team];
    private static readonly ScenarioKind[] KindsWithFlags = [ScenarioKind.TapFlag, ScenarioKind.Var];

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex SlugPattern();

    public async Task<ContentErrors> ValidateAsync(ScenarioInput input, CancellationToken ct) =>
        CheckScenario(input, await brands.GetNamesAsync(db, ct));

    public async Task<ContentErrors> ValidateAsync(ArticleInput input, CancellationToken ct) =>
        CheckArticle(input, await brands.GetNamesAsync(db, ct));

    // ───────────────────────── Scenario ─────────────────────────

    public static ContentErrors CheckScenario(ScenarioInput input, IReadOnlySet<string> brandNames)
    {
        var errors = new ContentErrors();
        CheckId(errors, "id", input.Id, MaxIdLength);
        if (input.Scenario is null)
        {
            errors.Add("scenario", "Chybí scénář.");
            return errors;
        }
        if (input.Id != input.Scenario.ScenarioId)
            errors.Add("id", "id se musí rovnat scenario.scenarioId.");
        if (input.World != input.Scenario.World)
            errors.Add("world", "world se musí rovnat scenario.world.");
        if (input.Level is < 1 or > 3)
            errors.Add("level", "level musí být 1, 2 nebo 3.");

        var kinds = input.Kinds ?? [];
        if (kinds.Count == 0)
            errors.Add("kinds", "Zadej aspoň jeden typ kola.");
        if (kinds.Distinct().Count() != kinds.Count)
            errors.Add("kinds", "Typy kol se nesmí opakovat.");

        var zones = ScenarioShape(errors, "scenario", input.Scenario, brandNames);
        var flags = input.FlagZoneIds ?? [];
        CheckFlags(errors, "flagZoneIds", flags, zones);

        if (input.IsScam)
        {
            if (input.Trigger is null)
                errors.Add("trigger", "Podvod musí mít trigger.");
            if (flags.Count == 0 && kinds.Any(KindsWithFlags.Contains))
                errors.Add("flagZoneIds", "Podvod v kole tapFlag/var potřebuje aspoň jednu vlajku.");
            if (input.Trigger is { } trigger && input.Breakdown is { } b && b.Trick != trigger)
                errors.Add("breakdown.trick", "breakdown.trick se musí rovnat trigger.");
        }
        else
        {
            if (input.Trigger is not null)
                errors.Add("trigger", "Legitimní zpráva má trigger null.");
            if (flags.Count > 0)
                errors.Add("flagZoneIds", "Legitimní zpráva nemá vlajky.");
            if (kinds.Any(k => !LegitKinds.Contains(k)))
                errors.Add("kinds", "Legitimní zpráva může být jen v kole blitz nebo var.");
        }

        CheckOptions(errors, input.Options, input.CorrectOptionId, kinds.Any(KindsWithOptions.Contains));

        if (input.Breakdown is { } breakdown)
        {
            var lines = breakdown.Lines ?? [];
            if (lines.Count is < 1 or > 3)
                errors.Add("breakdown.lines", "Rozbor má 1 až 3 řádky.");
            for (var i = 0; i < lines.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                    errors.Add($"breakdown.lines[{i}]", "Řádek nesmí být prázdný.");
                MaxLength(errors, $"breakdown.lines[{i}]", lines[i], MaxLineLength);
            }
        }

        // Real brand names anywhere in the text.
        var texts = new List<(string, string?)>();
        CollectTexts(texts, "scenario", input.Scenario);
        if (input.Options is { } options)
            for (var i = 0; i < options.Count; i++)
                texts.Add(($"options[{i}].text", options[i]?.Text));
        if (input.Breakdown?.Lines is { } bl)
            for (var i = 0; i < bl.Count; i++)
                texts.Add(($"breakdown.lines[{i}]", bl[i]));
        CheckRealBrands(errors, texts);
        return errors;
    }

    private static void CheckOptions(ContentErrors errors, IReadOnlyList<Option>? options, string? correctOptionId, bool required)
    {
        if (options is null)
        {
            if (required)
                errors.Add("options", "Kola liveChat, bet a team potřebují aspoň 2 možnosti.");
            if (correctOptionId is not null)
                errors.Add("correctOptionId", "Bez možností musí být correctOptionId null.");
            return;
        }

        if (options.Count < 2)
            errors.Add("options", "Zadej aspoň 2 možnosti.");
        if (options.Count > MaxOptions)
            errors.Add("options", $"Zadej nejvýš {MaxOptions} možností.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < options.Count; i++)
        {
            var option = options[i];
            if (option is null)
                continue;
            CheckId(errors, $"options[{i}].optionId", option.OptionId, MaxIdLength);
            if (option.OptionId is not null && !ids.Add(option.OptionId))
                errors.Add($"options[{i}].optionId", "optionId se opakuje.");
            if (string.IsNullOrWhiteSpace(option.Text))
                errors.Add($"options[{i}].text", "Text možnosti nesmí být prázdný.");
            MaxLength(errors, $"options[{i}].text", option.Text, MaxOptionTextLength);
        }
        if (correctOptionId is null)
            errors.Add("correctOptionId", "S možnostmi je correctOptionId povinné.");
        else if (!ids.Contains(correctOptionId))
            errors.Add("correctOptionId", "correctOptionId musí být jedno z options[].optionId.");
    }

    // ───────────────────────── Article ─────────────────────────

    public static ContentErrors CheckArticle(ArticleInput input, IReadOnlySet<string> brandNames)
    {
        var errors = new ContentErrors();
        if (string.IsNullOrEmpty(input.Slug) || input.Slug.Length > MaxSlugLength || !SlugPattern().IsMatch(input.Slug))
            errors.Add("slug", $"slug smí obsahovat jen a-z, 0-9 a pomlčku (max {MaxSlugLength} znaků).");
        Required(errors, "title", input.Title);
        Required(errors, "lead", input.Lead);
        MaxLength(errors, "title", input.Title, MaxTitleLength);
        MaxLength(errors, "lead", input.Lead, MaxLeadLength);

        HashSet<string> zones = [];
        if (input.Example is null)
            errors.Add("example", "Chybí ukázka.");
        else
        {
            zones = ScenarioShape(errors, "example", input.Example, brandNames);
            if (input.Example.World != input.World)
                errors.Add("world", "world se musí rovnat example.world.");
        }
        var flags = input.FlagZoneIds ?? [];
        CheckFlags(errors, "flagZoneIds", flags, zones);

        RequiredList(errors, "whyItWorks", input.WhyItWorks);
        RequiredList(errors, "whatToDo", input.WhatToDo);
        if (input.RealCase is { } realCase)
        {
            Required(errors, "realCase.text", realCase.Text);
            MaxLength(errors, "realCase.text", realCase.Text, MaxRealCaseLength);
            CheckUrl(errors, "realCase.sourceUrl", realCase.SourceUrl);
        }

        var texts = new List<(string, string?)> { ("title", input.Title), ("lead", input.Lead), ("realCase.text", input.RealCase?.Text) };
        if (input.Example is not null)
            CollectTexts(texts, "example", input.Example);
        AddAll(texts, "whyItWorks", input.WhyItWorks);
        AddAll(texts, "whatToDo", input.WhatToDo);
        CheckRealBrands(errors, texts);
        return errors;
    }

    // ───────────────────────── Stat ─────────────────────────

    public static ContentErrors CheckStat(Stat input)
    {
        var errors = new ContentErrors();
        CheckId(errors, "id", input.Id, MaxIdLength);
        Required(errors, "value", input.Value);
        Required(errors, "label", input.Label);
        MaxLength(errors, "value", input.Value, MaxStatValueLength);
        MaxLength(errors, "label", input.Label, MaxStatLabelLength);
        CheckUrl(errors, "sourceUrl", input.SourceUrl);
        CheckRealBrands(errors, [("value", input.Value), ("label", input.Label)]);
        return errors;
    }

    // ───────────────────────── Shared rules ─────────────────────────

    /// <summary>Checks a contract Scenario and returns its zone ids.</summary>
    private static HashSet<string> ScenarioShape(ContentErrors errors, string path, Scenario scenario, IReadOnlySet<string> brandNames)
    {
        var zones = new HashSet<string>(StringComparer.Ordinal);
        CheckId(errors, $"{path}.scenarioId", scenario.ScenarioId, MaxIdLength);
        if (scenario.Sender is null || string.IsNullOrWhiteSpace(scenario.Sender.Name))
            errors.Add($"{path}.sender.name", "Odesílatel musí mít jméno.");
        MaxLength(errors, $"{path}.sender.name", scenario.Sender?.Name, MaxNameLength);
        MaxLength(errors, $"{path}.sender.handle", scenario.Sender?.Handle, MaxNameLength);
        MaxLength(errors, $"{path}.brand", scenario.Brand, MaxNameLength);
        if (scenario.Brand is { } brand && !brandNames.Contains(brand))
            errors.Add($"{path}.brand", "brand musí být název z brands.json (jen vymyšlené značky).", ProblemCodes.RealBrand);

        var items = scenario.Items ?? [];
        if (items.Count == 0)
            errors.Add($"{path}.items", "Scénář musí mít aspoň jednu zprávu.");
        if (items.Count > MaxItems)
            errors.Add($"{path}.items", $"Scénář může mít nejvýš {MaxItems} zpráv.");
        var itemIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item is null)
                continue;
            var itemPath = $"{path}.items[{i}]";
            CheckId(errors, $"{itemPath}.itemId", item.ItemId, MaxIdLength);
            if (item.ItemId is not null && !itemIds.Add(item.ItemId))
                errors.Add($"{itemPath}.itemId", "itemId se opakuje.");
            if (item.DelayMs is < 0)
                errors.Add($"{itemPath}.delayMs", "delayMs nesmí být záporné.");
            var parts = item.Parts ?? [];
            if (parts.Count == 0)
                errors.Add($"{itemPath}.parts", "Zpráva musí mít aspoň jednu část.");
            if (parts.Count > MaxPartsPerItem)
                errors.Add($"{itemPath}.parts", $"Zpráva může mít nejvýš {MaxPartsPerItem} částí.");
            for (var j = 0; j < parts.Count; j++)
            {
                var zone = parts[j];
                if (zone is null)
                    continue;
                var zonePath = $"{itemPath}.parts[{j}]";
                CheckId(errors, $"{zonePath}.zoneId", zone.ZoneId, MaxIdLength);
                if (zone.ZoneId is not null && !zones.Add(zone.ZoneId))
                    errors.Add($"{zonePath}.zoneId", "zoneId se ve scénáři opakuje.");
                Required(errors, $"{zonePath}.text", zone.Text);
                MaxLength(errors, $"{zonePath}.text", zone.Text, MaxZoneTextLength);
            }
        }
        return zones;
    }

    private static void CheckFlags(ContentErrors errors, string field, IReadOnlyList<string> flags, HashSet<string> zones)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var flag in flags)
        {
            if (!seen.Add(flag))
                errors.Add(field, $"Vlajka '{flag}' se opakuje.");
            if (!zones.Contains(flag))
                errors.Add(field, $"Zóna '{flag}' ve scénáři neexistuje.", ProblemCodes.UnknownZone);
        }
    }

    private static void CollectTexts(List<(string, string?)> texts, string path, Scenario scenario)
    {
        texts.Add(($"{path}.brand", scenario.Brand));
        texts.Add(($"{path}.sender.name", scenario.Sender?.Name));
        texts.Add(($"{path}.sender.handle", scenario.Sender?.Handle));
        var items = scenario.Items ?? [];
        for (var i = 0; i < items.Count; i++)
        {
            var parts = items[i]?.Parts ?? [];
            for (var j = 0; j < parts.Count; j++)
                texts.Add(($"{path}.items[{i}].parts[{j}].text", parts[j]?.Text));
        }
    }

    private static void CheckRealBrands(ContentErrors errors, IEnumerable<(string Field, string? Text)> texts)
    {
        foreach (var (field, text) in texts)
            foreach (var hit in RealBrands.Find(text))
                errors.Add(field, $"Skutečná značka '{hit}' je zakázaná; použij parodii z brands.json.", ProblemCodes.RealBrand);
    }

    private static void AddAll(List<(string, string?)> texts, string field, IReadOnlyList<string>? values)
    {
        if (values is null)
            return;
        for (var i = 0; i < values.Count; i++)
            texts.Add(($"{field}[{i}]", values[i]));
    }

    private static void CheckId(ContentErrors errors, string field, string? id, int maxLength)
    {
        if (string.IsNullOrEmpty(id) || id.Length > maxLength || !IdPattern().IsMatch(id))
            errors.Add(field, $"Id smí obsahovat jen písmena bez diakritiky, číslice, '-' a '_' (max {maxLength} znaků).");
    }

    private static void Required(ContentErrors errors, string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            errors.Add(field, "Pole nesmí být prázdné.");
    }

    private static void RequiredList(ContentErrors errors, string field, IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0)
        {
            errors.Add(field, "Zadej aspoň jednu položku.");
            return;
        }
        if (values.Count > MaxListItems)
            errors.Add(field, $"Zadej nejvýš {MaxListItems} položek.");
        for (var i = 0; i < values.Count; i++)
        {
            Required(errors, $"{field}[{i}]", values[i]);
            MaxLength(errors, $"{field}[{i}]", values[i], MaxListItemLength);
        }
    }

    private static void MaxLength(ContentErrors errors, string field, string? value, int max)
    {
        if (value is { Length: var length } && length > max)
            errors.Add(field, $"Pole může mít nejvýš {max} znaků.");
    }

    private static void CheckUrl(ContentErrors errors, string field, string? url)
    {
        if (url is { Length: > MaxUrlLength } || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            errors.Add(field, "Zadej platnou adresu http(s) zdroje.");
    }
}
