// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Serializes a closed <see cref="Option{T}"/> as <c>{"isSome":true,"value":...}</c> or
/// <c>{"isSome":false}</c>.
/// </summary>
/// <typeparam name="T">The payload type.</typeparam>
/// <remarks>
/// The property names <c>isSome</c> and <c>value</c> are fixed and do not follow
/// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>. Two constructors exist for the same
/// reason as in <c>ResulTus.Serialization</c>: the parameterless one resolves the payload converter
/// from the ambient options, while the <see cref="JsonTypeInfo{T}"/> one is the Native AOT path.
/// </remarks>
public sealed class OptionJsonConverter<T> : JsonConverter<Option<T>>
{
    private readonly JsonTypeInfo<T>? _valueTypeInfo;

    /// <summary>
    /// Initializes a converter that resolves the payload converter from the
    /// <see cref="JsonSerializerOptions"/> in effect at each call.
    /// </summary>
    public OptionJsonConverter()
    {
    }

    /// <summary>
    /// Initializes a converter bound to source-generated metadata for the payload type.
    /// </summary>
    /// <param name="valueTypeInfo">
    /// The metadata for <typeparamref name="T"/> from a <see cref="JsonSerializerContext"/> declaring
    /// <c>[JsonSerializable(typeof(T))]</c>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="valueTypeInfo"/> is <c>null</c>.</exception>
    public OptionJsonConverter(JsonTypeInfo<T> valueTypeInfo)
    {
        ArgumentNullException.ThrowIfNull(valueTypeInfo);
        _valueTypeInfo = valueTypeInfo;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Option<T> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        writer.WriteStartObject();
        writer.WriteBoolean("isSome", value.IsSome);

        if (value.TryGetValue(out var inner))
        {
            writer.WritePropertyName("value");
            JsonPayloadConverter.Write(writer, inner, _valueTypeInfo, options);
        }

        writer.WriteEndObject();
    }

    /// <inheritdoc />
    public override Option<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected an Option object, found {reader.TokenType}.");
        }

        bool? isSome = null;
        var hasValue = false;
        T? value = default;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return isSome switch
                {
                    true when hasValue => Option<T>.Some(value!),
                    true => throw new JsonException("The Option object reports Some but carries no 'value'."),
                    false => Option<T>.None,
                    null => throw new JsonException("The Option object is missing the required 'isSome' property."),
                };
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"Unexpected token {reader.TokenType} while reading an Option.");
            }

            if (reader.ValueTextEquals("isSome"))
            {
                reader.Read();
                isSome = JsonPayloadConverter.ReadBoolean(ref reader, "isSome");
            }
            else if (reader.ValueTextEquals("value"))
            {
                reader.Read();
                value = JsonPayloadConverter.Read(ref reader, _valueTypeInfo, options);
                hasValue = true;
            }
            else
            {
                reader.Read();
                reader.Skip();
            }
        }

        throw new JsonException("Unexpected end of JSON while reading an Option.");
    }
}
