using System.Text.Json;
using Hacek.Api.Infrastructure.Config;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Api.Infrastructure.Vectors;

/// <summary>
/// RAG documents from the content database: only <b>approved</b> articles (so admin-created articles become
/// citable after approval and withdrawn ones drop out), plus the research file. Falls back to the seed files
/// (<see cref="FileRagDocumentSource"/>) when the database is unconfigured, unreachable, not migrated yet, or
/// has no articles at all (not seeded yet). Only our own content: never user input.
/// </summary>
public sealed class DbRagDocumentSource(
    FileRagDocumentSource files,
    ChunkStore store,
    IServiceProvider services,
    ILogger<DbRagDocumentSource> logger) : IRagDocumentSource
{
    public async Task<IReadOnlyList<RagDocument>> LoadAsync(CancellationToken ct)
    {
        var fileDocs = await files.LoadAsync(ct);
        var dbArticles = await TryLoadApprovedArticlesAsync(ct);
        if (dbArticles is null)
            return fileDocs;
        logger.LogInformation("RAG: {Articles} approved articles from the database", dbArticles.Count);
        return [.. dbArticles, .. fileDocs.Where(d => d.SourceKind != RagSourceKinds.Article)];
    }

    /// <summary>Approved DB articles, or null to use the seed files instead.</summary>
    private async Task<List<RagDocument>?> TryLoadApprovedArticlesAsync(CancellationToken ct)
    {
        if (services.GetService<MigrationState>() is { Ready: false })
            return null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await using var db = store.CreateContext();
            var rows = await db.Articles.AsNoTracking()
                .Select(a => new { a.Slug, a.Approved, a.Title, a.Lead, a.Example, a.WhyItWorks, a.WhatToDo, a.RealCase })
                .ToListAsync(timeout.Token);
            if (rows.Count == 0)
                return null;
            return [.. rows.Where(r => r.Approved).OrderBy(r => r.Slug, StringComparer.Ordinal).Select(r =>
                new RagDocument(r.Slug, RagSourceKinds.Article, r.Title,
                    FileRagDocumentSource.ArticleText(r.Title, r.Lead, ExampleText(r.Example), r.WhyItWorks, r.WhatToDo, RealCaseText(r.RealCase))))];
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogInformation("RAG: articles table unavailable ({ErrorType}); using seed files", ex.GetType().Name);
            return null;
        }
    }

    private static string ExampleText(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return FileRagDocumentSource.ScenarioText(doc.RootElement);
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static string? RealCaseText(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String
                ? t.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
