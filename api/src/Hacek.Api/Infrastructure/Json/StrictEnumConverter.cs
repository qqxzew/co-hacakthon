using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hacek.Api.Infrastructure.Json;

/// <summary>
/// Enums as exact strings: the camelCase member name, or <see cref="JsonStringEnumMemberNameAttribute"/>
/// when present. Unlike <see cref="JsonStringEnumConverter"/> it never falls back to
/// <see cref="Enum.TryParse(Type, string?, bool, out object?)"/>, so case variants, whitespace,
/// integers and comma-separated flag lists ("typed, wait") are rejected instead of becoming another
/// or an undefined value. Also used for dictionary keys (<c>Record&lt;TeamColor, Int&gt;</c>).
/// </summary>
public sealed class StrictEnumConverterFactory(JsonNamingPolicy namingPolicy) : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(StrictEnumConverter<>).MakeGenericType(typeToConvert), namingPolicy)!;
}

internal sealed class StrictEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    private readonly Dictionary<string, T> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<T, string> _byValue = [];

    public StrictEnumConverter(JsonNamingPolicy namingPolicy)
    {
        foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = (T)field.GetValue(null)!;
            var name = field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? namingPolicy.ConvertName(field.Name);
            _byName.Add(name, value);
            _byValue.Add(value, name);
        }
    }

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String ? Parse(reader.GetString()) : throw Invalid();

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Name(value));

    public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Parse(reader.GetString());

    public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WritePropertyName(Name(value));

    // Messages never echo the input: hub/REST input may end up in an exception log.
    private T Parse(string? text) =>
        text is not null && _byName.TryGetValue(text, out var value) ? value : throw Invalid();

    private string Name(T value) =>
        _byValue.TryGetValue(value, out var name)
            ? name
            : throw new JsonException($"Undefined {typeof(T).Name} value.");

    private static JsonException Invalid() => new($"Not a valid {typeof(T).Name} value.");
}
