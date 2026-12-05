using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hacek.Api.Infrastructure.Json;

/// <summary>
/// The contract's <c>Iso</c> type: UTC, always with milliseconds, e.g. "2026-12-05T09:15:40.000Z".
/// Sub-millisecond precision is truncated.
/// </summary>
public static class Iso
{
    public const string Pattern = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static string Format(DateTimeOffset value) =>
        value.UtcDateTime.ToString(Pattern, CultureInfo.InvariantCulture);

    public static bool TryParse(string? text, out DateTimeOffset value) =>
        DateTimeOffset.TryParseExact(
            text, Pattern, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);

    public static DateTimeOffset Parse(string text) =>
        TryParse(text, out var value)
            ? value
            : throw new FormatException($"Expected an Iso time like 2026-12-05T09:15:40.000Z, got '{text}'.");
}

/// <summary>Reads and writes <see cref="DateTimeOffset"/> strictly in the <see cref="Iso"/> format.</summary>
public sealed class IsoDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"Expected an Iso time string, got {reader.TokenType}.");

        var text = reader.GetString();
        return Iso.TryParse(text, out var value)
            ? value
            : throw new JsonException($"Expected an Iso time like 2026-12-05T09:15:40.000Z, got '{text}'.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Iso.Format(value));
}
