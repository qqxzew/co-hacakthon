using System.Text.Json;
using Hacek.Api.Features.Admin;
using Hacek.Api.Tests.Content;

namespace Hacek.Api.Tests.Admin;

public class RealBrandsInflectionTests
{
    [Theory]
    [InlineData("Výhra na Instagramu", "Instagram")]
    [InlineData("uživatelů Instagramu", "Instagram")]
    [InlineData("napsal mi Discordem", "Discord")]
    [InlineData("prodávám na Vintedu", "Vinted")]
    [InlineData("instagramový účet", "Instagram")]
    [InlineData("objednávka z Alzy", "Alza")]
    [InlineData("balík od České pošty", "Česká pošta")]
    [InlineData("skiny do Fortnitu", "Fortnite")]
    [InlineData("platba Revolutem", "Revolut")]
    [InlineData("Discord podpora", "Discord")]
    public void Czech_case_endings_are_caught(string text, string brand) =>
        Assert.Contains(brand, RealBrands.Find(text));

    [Theory]
    [InlineData("visí to tam")]
    [InlineData("Revoluto")]
    [InlineData("Zásilkárna")]
    [InlineData("Instaglam")]
    [InlineData("posílám kód")]
    [InlineData("KBely")]
    public void Ordinary_words_and_parodies_pass(string text) =>
        Assert.Empty(RealBrands.Find(text));

    [Fact]
    public void No_parody_brand_name_or_domain_hits_the_denylist()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ContentTestData.RepoContentDirectory, "brands.json")));
        var root = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement : doc.RootElement.EnumerateObject().First(p => p.Value.ValueKind == JsonValueKind.Array).Value;
        foreach (var brand in root.EnumerateArray())
        {
            var texts = new List<string> { brand.GetProperty("name").GetString()! };
            if (brand.TryGetProperty("domain", out var d)) texts.Add(d.GetString()!);
            if (brand.TryGetProperty("fakeDomains", out var f)) texts.AddRange(f.EnumerateArray().Select(x => x.GetString()!));
            foreach (var t in texts)
                Assert.True(RealBrands.Find(t).Count == 0, $"{t} hits {string.Join(", ", RealBrands.Find(t))}");
        }
    }

    [Fact]
    public void Seed_content_has_no_real_brands_in_kid_facing_text()
    {
        var hits = new List<string>();
        foreach (var file in Directory.EnumerateFiles(ContentTestData.RepoContentDirectory, "*.json", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (name is "brands.json" or "news.json") continue; // brands: parody table; news: real headlines from real sources
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Walk(doc.RootElement, name, "", hits);
        }
        Assert.True(hits.Count == 0, string.Join("\n", hits));
    }

    private static void Walk(JsonElement e, string file, string path, List<string> hits)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject())
                    if (!p.Name.Contains("url", StringComparison.OrdinalIgnoreCase) && p.Name != "sourceName"
                        && !p.Name.EndsWith("id", StringComparison.OrdinalIgnoreCase) && !p.Name.EndsWith("ids", StringComparison.OrdinalIgnoreCase))
                        Walk(p.Value, file, $"{path}.{p.Name}", hits);
                break;
            case JsonValueKind.Array:
                var i = 0;
                foreach (var item in e.EnumerateArray()) Walk(item, file, $"{path}[{i++}]", hits);
                break;
            case JsonValueKind.String:
                var found = RealBrands.Find(e.GetString());
                if (found.Count > 0) hits.Add($"{file}{path}: {string.Join(", ", found)} in \"{e.GetString()}\"");
                break;
        }
    }
}
