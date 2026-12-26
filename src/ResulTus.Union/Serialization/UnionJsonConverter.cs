// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Serializes a closed <see cref="Union{T1, T2}"/> as <c>{"isFirst":true,"first":...}</c> or
/// <c>{"isFirst":false,"second":...}</c>.
/// </summary>
/// <typeparam name="T1">The first alternative type.</typeparam>
/// <typeparam name="T2">The second alternative type.</typeparam>
/// <remarks>
/// The property names <c>isFirst</c>, <c>first</c> and <c>second</c> are fixed and do not follow
/// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>. The parameterless constructor resolves
/// the payload converter from the ambient options; the <see cref="JsonTypeInfo{T}"/> constructor is
/// the Native AOT path.
/// </remarks>
public sealed class UnionJsonConverter<T1, T2> : JsonConverter<Union<T1, T2>>
{
    private readonly UnionJsonReadOptions _readOptions;
    private readonly JsonTypeInfo<T1>? _firstTypeInfo;
    private readonly JsonTypeInfo<T2>? _secondTypeInfo;

    /// <summary>
    /// Initializes a converter that resolves the payload converters from the
    /// <see cref="JsonSerializerOptions"/> in effect at each call.
    /// </summary>
    public UnionJsonConverter()
    {
    }

    /// <summary>Initializes a converter using ambient payload metadata and an explicit read policy.</summary>
    /// <param name="readOptions">The envelope read policy.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    public UnionJsonConverter(UnionJsonReadOptions readOptions)
    {
        UnionJsonReadPolicy.Validate(readOptions);
        _readOptions = readOptions;
    }

    /// <summary>
    /// Initializes a converter bound to source-generated metadata for both alternatives.
    /// </summary>
    /// <param name="firstTypeInfo">The metadata for <typeparamref name="T1"/>.</param>
    /// <param name="secondTypeInfo">The metadata for <typeparamref name="T2"/>.</param>
    /// <exception cref="ArgumentNullException">Either argument is <c>null</c>.</exception>
    public UnionJsonConverter(JsonTypeInfo<T1> firstTypeInfo, JsonTypeInfo<T2> secondTypeInfo)
        : this(firstTypeInfo, secondTypeInfo, UnionJsonReadOptions.None)
    {
    }

    /// <summary>Initializes a converter using source-generated payload metadata and an explicit read policy.</summary>
    /// <param name="firstTypeInfo">Source-generated metadata for <typeparamref name="T1"/>.</param>
    /// <param name="secondTypeInfo">Source-generated metadata for <typeparamref name="T2"/>.</param>
    /// <param name="readOptions">The envelope read policy.</param>
    /// <exception cref="ArgumentNullException">A metadata argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    public UnionJsonConverter(JsonTypeInfo<T1> firstTypeInfo, JsonTypeInfo<T2> secondTypeInfo, UnionJsonReadOptions readOptions)
        : this(readOptions)
    {
        ArgumentNullException.ThrowIfNull(firstTypeInfo);
        ArgumentNullException.ThrowIfNull(secondTypeInfo);
        _firstTypeInfo = firstTypeInfo;
        _secondTypeInfo = secondTypeInfo;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Union<T1, T2> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        writer.WriteStartObject();
        writer.WriteBoolean("isFirst", value.IsFirst);

        if (value.TryGetFirst(out var first))
        {
            writer.WritePropertyName("first");
            JsonPayloadConverter.Write(writer, first, _firstTypeInfo, options);
        }
        else if (value.TryGetSecond(out var second))
        {
            writer.WritePropertyName("second");
            JsonPayloadConverter.Write(writer, second, _secondTypeInfo, options);
        }

        writer.WriteEndObject();
    }

    /// <inheritdoc />
    public override Union<T1, T2> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected a Union object, found {reader.TokenType}.");
        }

        bool? isFirst = null;
        var hasFirst = false;
        var hasSecond = false;
        T1? first = default;
        T2? second = default;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (isFirst is null)
                {
                    throw new JsonException("The Union object is missing the required 'isFirst' property.");
                }

                if (hasFirst && hasSecond)
                {
                    throw new JsonException("The Union object carries both 'first' and 'second'.");
                }

                if (isFirst.Value)
                {
                    return hasFirst
                        ? Union<T1, T2>.First(first!)
                        : throw new JsonException("The Union object reports First but carries no 'first'.");
                }

                return hasSecond
                    ? Union<T1, T2>.Second(second!)
                    : throw new JsonException("The Union object reports Second but carries no 'second'.");
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"Unexpected token {reader.TokenType} while reading a Union.");
            }

            if (reader.ValueTextEquals("isFirst"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, isFirst.HasValue, "isFirst");
                reader.Read();
                isFirst = JsonPayloadConverter.ReadBoolean(ref reader, "isFirst");
            }
            else if (reader.ValueTextEquals("first"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, hasFirst, "first");
                reader.Read();
                first = JsonPayloadConverter.Read(ref reader, _firstTypeInfo, options);
                hasFirst = true;
            }
            else if (reader.ValueTextEquals("second"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, hasSecond, "second");
                reader.Read();
                second = JsonPayloadConverter.Read(ref reader, _secondTypeInfo, options);
                hasSecond = true;
            }
            else
            {
                UnionJsonReadPolicy.CheckUnknown(_readOptions);
                reader.Read();
                reader.Skip();
            }
        }

        throw new JsonException("Unexpected end of JSON while reading a Union.");
    }
}
