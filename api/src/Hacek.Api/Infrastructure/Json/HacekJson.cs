using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Hacek.Api.Infrastructure.Json;

/// <summary>
/// The single JSON configuration for the contract, used by SignalR, HTTP and the contract tests.
/// <list type="bullet">
/// <item>camelCase properties; enums as exact camelCase strings (no integers, no case variants,
/// no flag lists), also as dictionary keys: <see cref="StrictEnumConverterFactory"/>.</item>
/// <item>Iso times via <see cref="IsoDateTimeOffsetConverter"/>.</item>
/// <item>Every key is written, also <c>null</c> ones (<c>field: T | null</c>); only properties marked
/// <c>[JsonIgnore(Condition = WhenWritingNull)]</c> (<c>field?: T</c>) are omitted when null.</item>
/// <item>Strict reading: unknown keys, missing keys, <c>null</c> in non-nullable members, <c>null</c>
/// list elements (<see cref="NonNullElementsConverterFactory"/>) and numbers sent as strings are rejected.</item>
/// <item>Union discriminators (<c>kind</c>, <c>item</c>) may appear anywhere in the object; a missing one
/// is a <see cref="JsonException"/> (→ 400 / hub 'invalid'), not a NotSupportedException (→ 500).</item>
/// </list>
/// </summary>
public static class HacekJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static void Apply(JsonSerializerOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);

        o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.DictionaryKeyPolicy = null;   // Record<Id, X> keys are ids and stay as-is
        o.PropertyNameCaseInsensitive = false;
        o.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        o.NumberHandling = JsonNumberHandling.Strict;
        o.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        o.RespectNullableAnnotations = true;
        o.RespectRequiredConstructorParameters = true;
        o.AllowOutOfOrderMetadataProperties = true;

        o.Converters.Add(new StrictEnumConverterFactory(JsonNamingPolicy.CamelCase));
        o.Converters.Add(new NonNullElementsConverterFactory());
        o.Converters.Add(new IsoDateTimeOffsetConverter());

        o.TypeInfoResolver = (o.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(RejectMissingDiscriminator);
    }

    /// <summary>Without a discriminator STJ tries to create the abstract union base and throws
    /// NotSupportedException; make that a JsonException like every other bad input.</summary>
    private static void RejectMissingDiscriminator(JsonTypeInfo info)
    {
        if (info.Kind == JsonTypeInfoKind.Object && info.Type.IsAbstract && info.PolymorphismOptions is not null)
        {
            var message = $"{info.Type.Name} needs its '{info.PolymorphismOptions.TypeDiscriminatorPropertyName}' discriminator.";
            info.CreateObject = () => throw new JsonException(message);
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(o);
        o.MakeReadOnly(populateMissingResolver: true);
        return o;
    }
}
