using System.Security.Cryptography;
using System.Text;

namespace Hacek.Api.Infrastructure.Vectors;

/// <summary>A chunk ready to embed. <see cref="Id"/> = <c>{source}#{index}</c>.</summary>
public sealed record RagChunk(string Id, string Source, string SourceKind, string Title, string Text, string Hash);

/// <summary>
/// Splits documents into ~500–800 token chunks with a small overlap. Tokens are estimated as
/// chars / 3.5 (Czech with diacritics tokenizes denser than English), so a chunk is ≤ 2800 chars and
/// aims for ≥ 1750. Splits on blank lines, then lines, then sentences; each chunk of a markdown document
/// carries its nearest heading for context.
/// </summary>
public static class Chunker
{
    public const int MaxChars = 2800;
    public const int MinChars = 1750;
    public const int OverlapChars = 350;

    public static IReadOnlyList<RagChunk> Chunk(RagDocument doc, string embeddingModel)
    {
        var pieces = Split(doc.Text);
        var chunks = new List<RagChunk>();
        var current = new StringBuilder();
        string? heading = null;
        string? currentHeading = null;
        string? last = null;
        var hasNew = false;

        void Emit()
        {
            var text = current.ToString().Trim();
            if (text.Length == 0)
                return;
            if (currentHeading is not null && !text.StartsWith(currentHeading, StringComparison.Ordinal))
                text = currentHeading + "\n" + text;
            var index = chunks.Count;
            chunks.Add(new RagChunk($"{doc.Source}#{index}", doc.Source, doc.SourceKind, doc.Title, text,
                Hash(embeddingModel, doc.Title, text)));
            current.Clear();
            hasNew = false;
            // Overlap: carry the tail of the previous piece into the next chunk.
            if (last is not null)
                current.Append(last.Length <= OverlapChars ? last : last[^OverlapChars..]).Append("\n\n");
        }

        foreach (var piece in pieces)
        {
            if (piece.StartsWith('#'))
                heading = piece.Split('\n')[0].Trim();
            if (hasNew && current.Length + piece.Length + 2 > MaxChars)
                Emit();
            if (!hasNew)
                currentHeading = heading;
            current.Append(piece).Append("\n\n");
            last = piece;
            hasNew = true;
        }
        // Never emit a final chunk that is only the overlap of the previous one.
        if (hasNew)
            Emit();
        return chunks;
    }

    /// <summary>Blocks (blank-line separated) no longer than <see cref="MaxChars"/> − overlap.</summary>
    public static IEnumerable<string> Split(string text)
    {
        const int limit = MaxChars - OverlapChars - 100;
        var blocks = text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var block in blocks)
        {
            if (block.Length <= limit)
            {
                yield return block;
                continue;
            }
            var sb = new StringBuilder();
            foreach (var line in SplitLong(block, limit))
            {
                if (sb.Length > 0 && sb.Length + line.Length + 1 > limit)
                {
                    yield return sb.ToString().Trim();
                    sb.Clear();
                }
                sb.Append(line).Append('\n');
            }
            if (sb.Length > 0)
                yield return sb.ToString().Trim();
        }
    }

    private static IEnumerable<string> SplitLong(string block, int limit)
    {
        foreach (var line in block.Split('\n'))
        {
            if (line.Length <= limit)
            {
                yield return line;
                continue;
            }
            // Sentence split, then a hard cut as the last resort.
            var sb = new StringBuilder();
            foreach (var sentence in line.Split(". "))
            {
                var s = sentence.EndsWith('.') ? sentence : sentence + ".";
                if (sb.Length > 0 && sb.Length + s.Length + 1 > limit)
                {
                    yield return sb.ToString().Trim();
                    sb.Clear();
                }
                while (s.Length > limit)
                {
                    yield return s[..limit];
                    s = s[limit..];
                }
                sb.Append(s).Append(' ');
            }
            if (sb.Length > 0)
                yield return sb.ToString().Trim();
        }
    }

    public static string Hash(string model, string title, string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{model}\n{title}\n{text}")));
}
