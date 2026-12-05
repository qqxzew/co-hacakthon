using Hacek.Api.Features.Check;
using Hacek.Api.Infrastructure.Vectors;

namespace Hacek.Api.Tests.Check;

public sealed class SafetyFilterTests
{
    [Theory]
    [InlineData("Zpráva je bezpečná.")]
    [InlineData("This looks safe.")]
    [InlineData("Vypadá to v pořádku.")]
    [InlineData("Ten odkaz je bezpečný")]
    [InlineData("Neboj, jsi v bezpečí.")]
    [InlineData("Tady je to bezpečno.")]
    [InlineData("Není to podvod.")]
    [InlineData("Je to legit, klidně klikni.")]
    [InlineData("Klidně zaplať, prodejce je ověřený.")]
    [InlineData("Nemusíš se bát.")]
    [InlineData("Zpráva je podle mě v pořádku.")]
    [InlineData("Zpráva vypadá celkem důvěryhodně.")]
    [InlineData("Ta nabídka působí docela legitimně.")]
    public void Declarations_of_safety_are_detected(string sentence) => Assert.True(SafetyFilter.DeclaresSafe(sentence));

    [Theory]
    [InlineData("Banka tě nikdy nežádá o převod na „bezpečný účet“.")]
    [InlineData("Podvodníci mluví o bezpečném účtu.")]
    [InlineData("Zavolej na Linku bezpečí 116 111.")]
    [InlineData("Linka bezpečí ti poradí nonstop.")]
    [InlineData("Ozvi se Bílému kruhu bezpečí na 116 006.")]
    [InlineData("Tahle zpráva není důvěryhodná.")]
    [InlineData("Nic z toho není v pořádku.")]
    [InlineData("Ověř si, jestli je ten obchod legit.")]
    [InlineData("Odkaz nevypadá důvěryhodně.")]
    public void Scam_phrases_and_help_lines_are_not_verdicts(string sentence) => Assert.False(SafetyFilter.DeclaresSafe(sentence));

    [Fact]
    public void Sanitize_drops_only_the_offending_sentence_and_falls_back_when_empty()
    {
        Assert.Equal("Kód nikomu nedávej.", SafetyFilter.Sanitize("Kód nikomu nedávej. Jinak je to bezpečné.", "x"));
        Assert.Equal("fallback", SafetyFilter.Sanitize("Je to bezpečné.", "fallback"));
        Assert.Equal("fallback", SafetyFilter.Sanitize(null, "fallback"));
    }

    [Theory]
    [InlineData("Pošli mi nahou fotku", true)]
    [InlineData("Jestli nezaplatíš, zveřejním to", true)]
    [InlineData("Neříkej to rodičům, je to naše tajemství", true)]
    [InlineData("Ahoj, zítřejší trénink začíná v 17:00", false)]
    [InlineData("Zadejte kód z SMS", false)]
    public void Help_signals(string text, bool expected) => Assert.Equal(expected, SafetyFilter.HasHelpSignals(text));

    [Fact]
    public void Sentence_buffer_releases_whole_sentences_and_drops_safe_ones_split_across_deltas()
    {
        var buffer = new SentenceBuffer();
        var output = buffer.Push("Řekni to ") + buffer.Push("dospělému. Ta stránka je bez") + buffer.Push("pečná. Nic ") + buffer.Push("nemaž.") + buffer.Flush();
        Assert.Equal("Řekni to dospělému. Nic nemaž.", output);
        Assert.Equal("", new SentenceBuffer().Push("bez tečky"));
    }

    [Fact]
    public void Sentence_buffer_drops_reassurance_split_across_deltas()
    {
        var buffer = new SentenceBuffer();
        var output = buffer.Push("Zavolej mámě. Neboj, jsi v bez") + buffer.Push("pečí. Není to pod") + buffer.Push("vod. Zpráva je podle mě ")
                     + buffer.Push("v pořádku. Linka bezpečí pomůže. ") + buffer.Push("Nemusíš se bát.") + buffer.Flush();
        Assert.Equal("Zavolej mámě. Linka bezpečí pomůže. ", output);
    }
}

public sealed class CheckAnalyzerParsingTests
{
    [Fact]
    public void Parses_fenced_json_and_rejects_garbage()
    {
        Assert.True(CheckAnalyzer.TryParseAnalysis("```json\n{\"findings\":[{\"quote\":\"a\",\"trick\":\"link\"}],\"helpAlert\":true}\n```", out var f, out var help));
        Assert.Single(f);
        Assert.True(help);
        Assert.False(CheckAnalyzer.TryParseAnalysis("not json", out _, out _));
        Assert.False(CheckAnalyzer.TryParseAnalysis("{\"other\": 1}", out _, out _));
    }

    [Fact]
    public void Validate_fixes_quotes_maps_tricks_and_drops_unknown_slugs()
    {
        var raw = new[]
        {
            new CheckAnalyzer.RawFinding("KÓD  z sms", "code_request", null, "", "kuryr-na-bazaru"),
            new CheckAnalyzer.RawFinding("kód z SMS", "link", "dup", "dup", null),
            new CheckAnalyzer.RawFinding("", "link", "x", "y", null),
            new CheckAnalyzer.RawFinding("cizí text", "3", "x", "y", "made-up"),
        };
        var result = CheckAnalyzer.Validate(raw, "Pošli mi kód z SMS hned.", new HashSet<string> { "kuryr-na-bazaru" });

        Assert.Equal(2, result.Count);
        Assert.Equal("kód z SMS", result[0].Quote);
        Assert.Equal(CheckTrick.CodeRequest, result[0].Trick);
        Assert.Equal("kuryr-na-bazaru", result[0].ArticleSlug);
        Assert.NotEmpty(result[0].Explanation);
        Assert.NotEmpty(result[0].HowToVerify);
        Assert.Equal(CheckTrick.Other, result[1].Trick);
        Assert.Null(result[1].ArticleSlug);
    }
}

public sealed class ImageMetadataTests
{
    public static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>SOI, APP1 "Exif" (GPS would live here), APP0, SOS + data, EOI.</summary>
    public static byte[] JpegWithExif() =>
    [
        0xFF, 0xD8,
        0xFF, 0xE1, 0x00, 0x08, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
        0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46,
        0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0x33,
        0xFF, 0xD9,
    ];

    private static byte[] PngChunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(chunk, (uint)data.Length);
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        return chunk;
    }

    [Fact]
    public void Sniff_accepts_png_and_jpeg_only()
    {
        Assert.Equal("image/png", CheckMessage.Sniff(PngSignature));
        Assert.Equal("image/jpeg", CheckMessage.Sniff(JpegWithExif()));
        Assert.Null(CheckMessage.Sniff("GIF89a"u8));
        Assert.Null(CheckMessage.Sniff([]));
    }

    [Fact]
    public void Jpeg_app1_is_removed_and_the_rest_kept()
    {
        var stripped = ImageMetadata.Strip(JpegWithExif(), "image/jpeg");
        Assert.NotNull(stripped);
        Assert.Equal(-1, stripped.AsSpan().IndexOf("Exif"u8));
        Assert.Equal([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0x33, 0xFF, 0xD9], stripped);
    }

    [Fact]
    public void Png_text_chunks_are_removed()
    {
        byte[] png = [.. PngSignature, .. PngChunk("IHDR", new byte[13]), .. PngChunk("tEXt", "GPS 50.1"u8.ToArray()),
            .. PngChunk("IDAT", [1, 2, 3]), .. PngChunk("IEND", [])];
        var stripped = ImageMetadata.Strip(png, "image/png");
        Assert.NotNull(stripped);
        Assert.Equal(-1, stripped.AsSpan().IndexOf("tEXt"u8));
        Assert.NotEqual(-1, stripped.AsSpan().IndexOf("IDAT"u8));
        Assert.Equal(png.Length - 20, stripped.Length);
    }

    [Fact]
    public void Malformed_files_are_rejected()
    {
        byte[] broken = [0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF];
        Assert.Null(ImageMetadata.Strip(broken, "image/jpeg"));
        Assert.Null(ImageMetadata.Strip([.. PngSignature, 0, 0, 0, 99], "image/png"));
    }

    [Fact]
    public void Jpeg_data_after_eoi_is_dropped_including_mpo_secondary_exif()
    {
        byte[] mpo = [.. JpegWithExif(), .. JpegWithExif()];
        var stripped = ImageMetadata.Strip(mpo, "image/jpeg");
        Assert.NotNull(stripped);
        Assert.NotNull(stripped);
        Assert.Equal(-1, stripped.AsSpan().IndexOf("Exif"u8));
        Assert.Equal([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0x33, 0xFF, 0xD9], stripped);
    }

    [Fact]
    public void Jpeg_app1_between_progressive_scans_is_dropped_and_stuffing_kept()
    {
        byte[] progressive =
        [
            0xFF, 0xD8,
            0xFF, 0xDA, 0x00, 0x02, 0x11, 0xFF, 0x00, 0x22, 0xFF, 0xD0, 0x33,
            0xFF, 0xE1, 0x00, 0x06, (byte)'E', (byte)'x', (byte)'i', (byte)'f',
            0xFF, 0xDA, 0x00, 0x02, 0x44,
            0xFF, 0xD9,
        ];
        var stripped = ImageMetadata.Strip(progressive, "image/jpeg");
        Assert.NotNull(stripped);
        Assert.Equal(
            [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0xFF, 0x00, 0x22, 0xFF, 0xD0, 0x33, 0xFF, 0xDA, 0x00, 0x02, 0x44, 0xFF, 0xD9],
            stripped);
    }

    [Fact]
    public void Jpeg_without_eoi_is_rejected() =>
        Assert.Null(ImageMetadata.Strip([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22], "image/jpeg"));
}

public sealed class ChunkerTests
{
    [Fact]
    public void Long_documents_split_into_bounded_chunks_with_stable_ids_and_hashes()
    {
        var paragraphs = Enumerable.Range(0, 40).Select(i => $"Odstavec {i}: " + string.Join(' ', Enumerable.Repeat("slovo", 40)));
        var doc = new RagDocument("research", RagSourceKinds.Research, "R", "# Nadpis\n\n" + string.Join("\n\n", paragraphs));

        var chunks = Chunker.Chunk(doc, "m1");

        Assert.True(chunks.Count >= 3);
        Assert.All(chunks, c => Assert.True(c.Text.Length <= Chunker.MaxChars + 100, $"chunk {c.Id} has {c.Text.Length} chars"));
        Assert.Equal([.. Enumerable.Range(0, chunks.Count).Select(i => $"research#{i}")], chunks.Select(c => c.Id).ToArray());
        Assert.All(chunks, c => Assert.StartsWith("# Nadpis", c.Text));
        Assert.Equal(chunks.Select(c => c.Hash), Chunker.Chunk(doc, "m1").Select(c => c.Hash));
        Assert.NotEqual(chunks[0].Hash, Chunker.Chunk(doc, "m2")[0].Hash);
        // Overlap: each chunk after the first starts with the tail of the previous one.
        Assert.Contains("Odstavec", chunks[1].Text[..200]);
    }

    [Fact]
    public void Short_document_is_one_chunk()
    {
        var chunks = Chunker.Chunk(new RagDocument("a", RagSourceKinds.Article, "T", "Krátký text."), "m");
        Assert.Equal("Krátký text.", Assert.Single(chunks).Text);
    }

    [Fact]
    public void Articles_are_parsed_and_unapproved_skipped()
    {
        var docs = FileRagDocumentSource.ParseArticles("""
            [{"slug":"a","title":"A","lead":"L","example":{"items":[{"parts":[{"zoneId":"z1","text":"pošli kód"}]}]},"whatToDo":["Nedávej kód."]},
             {"slug":"b","approved":false,"title":"B"}]
            """).ToList();
        var doc = Assert.Single(docs);
        Assert.Equal("a", doc.Source);
        Assert.Contains("pošli kód", doc.Text);
        Assert.Contains("Nedávej kód.", doc.Text);
    }

    [Fact]
    public void Keyword_fallback_finds_chunks_without_embeddings()
    {
        var index = new InMemoryVectorIndex();
        var chunks = new[]
        {
            new RagChunk("a#0", "a", RagSourceKinds.Article, "A", "Kurýr a platba přes odkaz", "h1"),
            new RagChunk("b#0", "b", RagSourceKinds.Article, "B", "Hlasování v soutěži", "h2"),
        };
        index.Set(chunks, new Dictionary<string, float[]>());

        var hits = index.SearchKeywords("kuryr poslal platbu odkazem, platba", 6);

        Assert.Equal("a#0", hits[0].Chunk.Id);
        Assert.Empty(index.Search(new float[4], 6));
    }
}

public class CheckLimiterTests
{
    [Fact]
    public async Task Refusal_carries_retry_after_within_the_minute()
    {
        using var limiter = new CheckLimiter(Microsoft.Extensions.Options.Options.Create(new CheckOptions { RequestsPerMinute = 1 }));
        using (var first = await limiter.TryAcquireAsync(CancellationToken.None))
            Assert.True(first.Acquired);
        using var second = await limiter.TryAcquireAsync(CancellationToken.None);
        Assert.False(second.Acquired);
        Assert.InRange(second.RetryAfterSeconds, 1, 60);
    }
}
