using System.Text.Json;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Json;
using Db = Hacek.Database.Entities;

namespace Hacek.Api.Features.Admin;

/// <summary>Contract records ↔ database entities. Enums are stored as their contract (camelCase) names,
/// JSON payloads as contract JSON (HacekJson).</summary>
public static class AdminMapping
{
    public static string Wire<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    public static T ParseWire<T>(string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _)
            ? parsed
            : throw new InvalidOperationException($"Stored value is not a {typeof(T).Name}.");

    /// <summary>Strict query-string parsing: only exact contract names ("easyMoney").</summary>
    public static bool TryParseQuery<T>(string? value, out T parsed) where T : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<T>())
            if (Wire(candidate) == value)
            {
                parsed = candidate;
                return true;
            }
        parsed = default;
        return false;
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, HacekJson.Options);

    private static T? FromJson<T>(string? json) where T : class =>
        string.IsNullOrWhiteSpace(json) || json.Trim() is "null" or "{}" ? null : JsonSerializer.Deserialize<T>(json, HacekJson.Options);

    // ───────────── Scenario ─────────────

    public static void Apply(Db.Scenario entity, ScenarioInput input, DateTimeOffset now)
    {
        entity.Approved = false;
        entity.IsScam = input.IsScam;
        entity.Trigger = input.Trigger is { } t ? Wire(t) : null;
        entity.World = Wire(input.World);
        entity.Level = input.Level;
        entity.Kinds = input.Kinds.Select(Wire).ToArray();
        entity.FlagZoneIds = input.FlagZoneIds.ToArray();
        entity.Options = input.Options is null ? "null" : Json(input.Options);
        entity.CorrectOptionId = input.CorrectOptionId;
        entity.Breakdown = input.Breakdown is null ? "null" : Json(input.Breakdown);
        entity.Content = Json(input.Scenario);
        entity.UpdatedAt = now;
    }

    public static Db.Scenario NewScenario(ScenarioInput input, DateTimeOffset now)
    {
        var entity = new Db.Scenario { Id = input.Id, World = "", Content = "" };
        Apply(entity, input, now);
        return entity;
    }

    public static ScenarioRecord ToRecord(Db.Scenario e)
    {
        var options = FromJson<List<Option>>(e.Options);
        if (options is { Count: 0 } && e.CorrectOptionId is null)
            options = null; // seed default "[]" means "no options"
        return new ScenarioRecord
        {
            Id = e.Id,
            IsScam = e.IsScam,
            Trigger = e.Trigger is null ? null : ParseWire<Trigger>(e.Trigger),
            World = ParseWire<World>(e.World),
            Level = e.Level,
            Kinds = e.Kinds.Select(ParseWire<ScenarioKind>).ToList(),
            FlagZoneIds = e.FlagZoneIds,
            Options = options,
            CorrectOptionId = e.CorrectOptionId,
            Breakdown = FromJson<Breakdown>(e.Breakdown),
            Scenario = FromJson<Scenario>(e.Content) ?? throw new InvalidOperationException("Stored scenario has no content."),
            Approved = e.Approved,
            UpdatedAt = e.UpdatedAt,
        };
    }

    // ───────────── Article ─────────────

    public static void Apply(Db.Article entity, ArticleInput input, DateTimeOffset now)
    {
        entity.Approved = false;
        entity.World = Wire(input.World);
        entity.Trick = Wire(input.Trick);
        entity.Title = input.Title;
        entity.Lead = input.Lead;
        entity.Example = Json(input.Example);
        entity.FlagZoneIds = input.FlagZoneIds.ToArray();
        entity.WhyItWorks = input.WhyItWorks.ToArray();
        entity.WhatToDo = input.WhatToDo.ToArray();
        entity.RealCase = input.RealCase is null ? "null" : Json(input.RealCase);
        entity.UpdatedAt = now;
    }

    public static Db.Article NewArticle(ArticleInput input, DateTimeOffset now)
    {
        var entity = new Db.Article { Slug = input.Slug, World = "", Trick = "", Title = "", Lead = "", Example = "" };
        Apply(entity, input, now);
        return entity;
    }

    public static ArticleRecord ToRecord(Db.Article e) => new()
    {
        Slug = e.Slug,
        World = ParseWire<World>(e.World),
        Title = e.Title,
        Lead = e.Lead,
        Trick = ParseWire<Trigger>(e.Trick),
        Example = FromJson<Scenario>(e.Example) ?? throw new InvalidOperationException("Stored article has no example."),
        FlagZoneIds = e.FlagZoneIds,
        WhyItWorks = e.WhyItWorks,
        WhatToDo = e.WhatToDo,
        RealCase = FromJson<RealCase>(e.RealCase),
        UpdatedAt = e.UpdatedAt,
        Approved = e.Approved,
    };

    // ───────────── Stat ─────────────

    public static void Apply(Db.Stat entity, Stat input, DateTimeOffset now)
    {
        entity.Approved = false;
        entity.Value = input.Value;
        entity.Label = input.Label;
        entity.SourceUrl = input.SourceUrl;
        entity.UpdatedAt = now;
    }

    public static Db.Stat NewStat(Stat input, DateTimeOffset now)
    {
        var entity = new Db.Stat { Id = input.Id, Value = "", Label = "", SourceUrl = "" };
        Apply(entity, input, now);
        return entity;
    }

    public static StatRecord ToRecord(Db.Stat e) => new()
    {
        Id = e.Id,
        Value = e.Value,
        Label = e.Label,
        SourceUrl = e.SourceUrl,
        Approved = e.Approved,
        UpdatedAt = e.UpdatedAt,
    };
}
