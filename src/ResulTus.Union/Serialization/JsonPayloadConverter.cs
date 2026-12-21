// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Writes and reads a payload through source-generated metadata when available, or through the
/// converter registered on the ambient options otherwise.
/// </summary>
internal static class JsonPayloadConverter
{
    /// <summary>Writes <paramref name="value"/>, as JSON null when the payload is null.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="writer">The writer to write to.</param>
    /// <param name="value">The payload.</param>
    /// <param name="typeInfo">Source-generated metadata, when the converter was built for AOT.</param>
    /// <param name="options">The serializer options in effect.</param>
    public static void Write<T>(
        Utf8JsonWriter writer,
        T value,
        JsonTypeInfo<T>? typeInfo,
        JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        if (typeInfo is not null)
        {
            JsonSerializer.Serialize(writer, value, typeInfo);
            return;
        }

        GetConverter<T>(options).Write(writer, value, options);
    }

    /// <summary>Reads a payload.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="reader">The reader positioned at the payload.</param>
    /// <param name="typeInfo">Source-generated metadata, when the converter was built for AOT.</param>
    /// <param name="options">The serializer options in effect.</param>
    /// <returns>The payload.</returns>
    public static T? Read<T>(
        ref Utf8JsonReader reader,
        JsonTypeInfo<T>? typeInfo,
        JsonSerializerOptions options)
    {
        return typeInfo is not null
            ? JsonSerializer.Deserialize(ref reader, typeInfo)
            : GetConverter<T>(options).Read(ref reader, typeof(T), options);
    }

    /// <summary>Reads a JSON boolean property, rejecting anything else.</summary>
    /// <param name="reader">The reader positioned at the value.</param>
    /// <param name="propertyName">The property name used in the error message.</param>
    /// <returns>The boolean value.</returns>
    /// <exception cref="JsonException">The token is not <c>true</c> or <c>false</c>.</exception>
    public static bool ReadBoolean(ref Utf8JsonReader reader, string propertyName) => reader.TokenType switch
    {
        JsonTokenType.True => true,
        JsonTokenType.False => false,
        _ => throw new JsonException(
            $"Expected 'true' or 'false' for '{propertyName}', found {reader.TokenType}."),
    };

    [UnconditionalSuppressMessage(
        "Aot",
        "IL3050:RequiresDynamicCode",
        Justification = "Only the parameterless converter constructor reaches this path; it resolves an arbitrary generic argument through JsonSerializerOptions.GetConverter. Native AOT callers use the JsonTypeInfo<T> constructor instead.")]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "Only the parameterless converter constructor reaches this path; it resolves an arbitrary generic argument through JsonSerializerOptions.GetConverter. Native AOT callers use the JsonTypeInfo<T> constructor instead.")]
    private static JsonConverter<T> GetConverter<T>(JsonSerializerOptions options)
        => (JsonConverter<T>)options.GetConverter(typeof(T));
}
