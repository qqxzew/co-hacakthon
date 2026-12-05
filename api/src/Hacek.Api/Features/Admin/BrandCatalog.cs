using System.Text.Json;
using Hacek.Database;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Api.Features.Admin;

/// <summary>The fake parody brand names an admin may use in <c>Scenario.brand</c>.</summary>
public interface IBrandCatalog
{
    Task<IReadOnlySet<string>> GetNamesAsync(HacekDbContext db, CancellationToken ct);
}

/// <summary>
/// Brand names from content/brands.json (Admin:BrandsFile, or found by walking up from the content root
/// and the app directory) united with the <c>brands</c> table, so it works with or without the seed file
/// in the image. Names compare case-insensitively.
/// </summary>
public sealed class BrandCatalog(string? configuredFile, string contentRoot, ILogger<BrandCatalog> logger) : IBrandCatalog
{
    private readonly Lazy<IReadOnlyList<string>> _fileNames = new(() => LoadFile(configuredFile, contentRoot, logger));

    public async Task<IReadOnlySet<string>> GetNamesAsync(HacekDbContext db, CancellationToken ct)
    {
        var names = new HashSet<string>(_fileNames.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var name in await db.Brands.AsNoTracking().Select(b => b.Name).ToListAsync(ct))
            names.Add(name);
        return names;
    }

    private static IReadOnlyList<string> LoadFile(string? configuredFile, string contentRoot, ILogger logger)
    {
        var path = !string.IsNullOrWhiteSpace(configuredFile) ? configuredFile : Find(contentRoot) ?? Find(AppContext.BaseDirectory);
        if (path is null || !File.Exists(path))
        {
            logger.LogInformation("brands.json not found; admin brand check uses the brands table only");
            return [];
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("brands").EnumerateArray()
            .Select(b => b.GetProperty("name").GetString())
            .OfType<string>()
            .ToList();
    }

    private static string? Find(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "content", "brands.json");
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
