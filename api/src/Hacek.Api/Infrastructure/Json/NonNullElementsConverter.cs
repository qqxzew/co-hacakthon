using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hacek.Api.Infrastructure.Json;

/// <summary>
/// <c>RespectNullableAnnotations</c> doesn't look inside generic collections, so <c>[null]</c> would
/// pass for an <c>IReadOnlyList&lt;Option&gt;</c>. This converter rejects null elements in
/// <see cref="IReadOnlyList{T}"/> / <see cref="List{T}"/> of reference types. The contract has no
/// list of nullable elements; if one is ever added, its type must not be covered here.
/// A null list itself is still handled by the serializer (and its nullability rules).
/// </summary>
public sealed class NonNullElementsConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        if (!typeToConvert.IsGenericType || typeToConvert.GetGenericArguments()[0].IsValueType)
            return false;
        var definition = typeToConvert.GetGenericTypeDefinition();
        return definition == typeof(IReadOnlyList<>) || definition == typeof(List<>);
    }

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(NonNullElementsConverter<,>).MakeGenericType(typeToConvert, typeToConvert.GetGenericArguments()[0]))!;
}

internal sealed class NonNullElementsConverter<TList, T> : JsonConverter<TList>
    where TList : class, IEnumerable<T>
    where T : class
{
    public override TList Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException($"Expected an array of {typeof(T).Name}.");

        var list = new List<T>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType == JsonTokenType.Null)
                throw new JsonException($"null is not a valid {typeof(T).Name} element.");
            list.Add(JsonSerializer.Deserialize<T>(ref reader, options)!);
        }
        return (TList)(object)list;
    }

    public override void Write(Utf8JsonWriter writer, TList value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value)
            JsonSerializer.Serialize(writer, item, options);   // declared type T: unions keep their discriminator
        writer.WriteEndArray();
    }
}
