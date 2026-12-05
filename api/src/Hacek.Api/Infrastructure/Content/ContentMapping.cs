// Owner: content. Seed files and database rows → the immutable snapshot records (and seed files → new
// rows for the seeder). Database JSON columns are read through AdminMapping, the one place that knows
// how the admin API stores them.

using Hacek.Api.Features.Admin;
using Hacek.Api.Features.Articles;
using Hacek.Api.Features.Faq;
using Hacek.Api.Features.News;
using Db = Hacek.Database.Entities;

namespace Hacek.Api.Infrastructure.Content;

public static class ContentMapping
{
    // ───────────── Seed files → snapshot ─────────────

    public static ScenarioDef ToDef(ScenarioInput s) => new(
        s.Id, s.IsScam, s.Trigger, s.World, s.Level,
        [.. s.Kinds], [.. s.FlagZoneIds],
        s.Options is null ? null : [.. s.Options],
        s.CorrectOptionId, s.Breakdown, s.Scenario);

    /// <summary>Always the exact contract <see cref="Article"/> type (never a subtype such as ArticleFile or
    /// ArticleRecord): HTTP results serialize the runtime type, so a subtype would leak extra keys.</summary>
    public static Article ToArticle(ArticleInput a, DateTimeOffset updatedAt) => new()
    {
        Slug = a.Slug,
        World = a.World,
        Title = a.Title,
        Lead = a.Lead,
        Trick = a.Trick,
        Example = a.Example,
        FlagZoneIds = [.. a.FlagZoneIds],
        WhyItWorks = [.. a.WhyItWorks],
        WhatToDo = [.. a.WhatToDo],
        RealCase = a.RealCase,
        UpdatedAt = updatedAt,
    };

    public static StatDef ToDef(Features.Stats.Stat s) => new(s.Id, s.Value, s.Label, s.SourceUrl);

    public static NewsItem ToNews(NewsFile n) => new()
    {
        Id = n.Id,
        PublishedAt = n.PublishedAt,
        Title = n.Title,
        Summary = n.Summary,
        World = n.World,
        Trick = n.Trick,
        SourceUrl = n.SourceUrl,
        SourceName = n.SourceName,
    };

    public static FaqItem ToFaq(FaqFile f) => new()
    {
        Id = f.Id,
        Audience = f.Audience,
        Question = f.Question,
        Answer = f.Answer,
        Order = f.Order,
    };

    public static AvatarCatalog ToAvatars(AvatarsFile a) => new(
        [.. a.Skins.Select(s => new AvatarEntry(s.Id, s.Label, s.Default))],
        [.. a.Animals.Select(x => new AvatarEntry(x.Id, x.Label, false))],
        [.. a.Cosmetics]);

    public static BrandDef Copy(BrandDef b) => b with { FakeDomains = [.. b.FakeDomains] };

    // ───────────── Database rows → snapshot ─────────────

    public static ScenarioDef ToDef(Db.Scenario row) => ToDef(AdminMapping.ToRecord(row));

    public static Article ToArticle(Db.Article row)
    {
        var record = AdminMapping.ToRecord(row);
        return ToArticle(record, record.UpdatedAt);
    }

    public static StatDef ToDef(Db.Stat row) => new(row.Id, row.Value, row.Label, row.SourceUrl);

    public static BrandDef ToDef(Db.Brand row) => new(
        row.Id, row.Name, row.ParodyOf, row.Domain, [.. row.FakeDomains], row.Currency, row.Premium);

    // ───────────── Seed files → new rows (seeder) ─────────────

    public static Db.Scenario NewRow(ScenarioFile file, DateTimeOffset now)
    {
        var row = AdminMapping.NewScenario(file, now);
        row.Approved = file.Approved;
        return row;
    }

    public static Db.Article NewRow(ArticleFile file, DateTimeOffset now)
    {
        var row = AdminMapping.NewArticle(file, now);
        row.Approved = file.Approved;
        return row;
    }

    public static Db.Stat NewRow(StatFile file, DateTimeOffset now)
    {
        var row = AdminMapping.NewStat(file, now);
        row.Approved = file.Approved;
        return row;
    }

    public static Db.Brand NewRow(BrandDef brand) => new()
    {
        Id = brand.Id,
        Name = brand.Name,
        ParodyOf = brand.ParodyOf,
        Domain = brand.Domain,
        FakeDomains = [.. brand.FakeDomains],
        Currency = brand.Currency,
        Premium = brand.Premium,
    };
}
