using System.Buffers.Binary;

namespace Hacek.Api.Features.Check;

/// <summary>
/// Strips metadata (EXIF incl. GPS, XMP, IPTC, comments, text chunks) from PNG/JPEG without decoding pixels,
/// so it never reaches the model provider. No image library: JPEG drops APP1/APP13/COM segments (also between
/// progressive scans) and everything after the first EOI (MPO / multi-picture files from phone cameras append
/// a second JPEG with its own EXIF there); PNG drops eXIf/tEXt/iTXt/zTXt/tIME chunks and anything after IEND.
/// A file that doesn't parse cleanly returns <c>null</c>: the caller rejects it (415) rather than forwarding
/// bytes that might still carry metadata.
/// </summary>
public static class ImageMetadata
{
    public static byte[]? Strip(byte[] bytes, string mediaType) => mediaType switch
    {
        "image/jpeg" => StripJpeg(bytes),
        "image/png" => StripPng(bytes),
        _ => null,
    };

    private static byte[]? StripJpeg(byte[] b)
    {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8)
            return null;
        using var output = new MemoryStream(b.Length);
        output.Write(b, 0, 2);
        var pos = 2;
        while (pos < b.Length)
        {
            if (b[pos] != 0xFF)
                return null;
            var markerStart = pos;
            while (pos < b.Length && b[pos] == 0xFF)
                pos++;
            if (pos >= b.Length)
                return null;
            var marker = b[pos++];
            if (marker == 0xD9)
            {
                // End of image: drop everything after it (trailing data, MPO secondary images with EXIF).
                output.Write([0xFF, 0xD9]);
                return output.ToArray();
            }
            if (marker is >= 0xD0 and <= 0xD7 or 0x01)
            {
                output.Write(b, markerStart, pos - markerStart);
                continue;
            }
            if (pos + 2 > b.Length)
                return null;
            var length = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(pos, 2));
            if (length < 2 || pos + length > b.Length)
                return null;
            var drop = marker is 0xE1 or 0xED or 0xFE; // APP1 (EXIF/XMP), APP13 (IPTC), COM
            if (!drop)
                output.Write(b, markerStart, pos + length - markerStart);
            pos += length;

            if (marker == 0xDA)
            {
                // Start of scan: copy entropy-coded data up to the next real marker (0xFF followed by
                // something other than 0x00 stuffing or RSTn), then continue with the segment loop.
                var dataStart = pos;
                while (pos + 1 < b.Length)
                {
                    if (b[pos] != 0xFF)
                    {
                        pos++;
                        continue;
                    }
                    var next = b[pos + 1];
                    if (next == 0x00 || next is >= 0xD0 and <= 0xD7)
                        pos += 2; // stuffed 0xFF or restart marker: still scan data
                    else if (next == 0xFF)
                        pos++; // fill byte before a marker
                    else
                        break; // a real marker (EOI, DHT, next SOS, APPn …)
                }
                if (pos >= b.Length - 1)
                    return null; // no EOI: truncated
                output.Write(b, dataStart, pos - dataStart);
            }
        }
        return null;
    }

    private static readonly HashSet<string> PngDrop = ["eXIf", "tEXt", "iTXt", "zTXt", "tIME"];

    private static byte[]? StripPng(byte[] b)
    {
        if (b.Length < 8)
            return null;
        using var output = new MemoryStream(b.Length);
        output.Write(b, 0, 8);
        var pos = 8;
        while (pos + 12 <= b.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(pos, 4));
            if (length > int.MaxValue || pos + 12 + (long)length > b.Length)
                return null;
            var type = System.Text.Encoding.ASCII.GetString(b, pos + 4, 4);
            var total = 12 + (int)length;
            if (!PngDrop.Contains(type))
                output.Write(b, pos, total);
            pos += total;
            if (type == "IEND")
                return output.ToArray();
        }
        return null;
    }
}
