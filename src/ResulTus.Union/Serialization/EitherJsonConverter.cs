// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Serializes a closed <see cref="Either{TLeft, TRight}"/> as
/// <c>{"isLeft":true,"left":...}</c> or <c>{"isLeft":false,"right":...}</c>.
/// </summary>
/// <typeparam name="TLeft">The left alternative type.</typeparam>
/// <typeparam name="TRight">The right alternative type.</typeparam>
/// <remarks>
/// The property names <c>isLeft</c>, <c>left</c> and <c>right</c> are fixed and do not follow
/// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>. The parameterless constructor resolves
/// the payload converter from the ambient options; the <see cref="JsonTypeInfo{T}"/> constructor is
/// the Native AOT path.
/// </remarks>
public sealed class EitherJsonConverter<TLeft, TRight> : JsonConverter<Either<TLeft, TRight>>
{
    private readonly UnionJsonReadOptions _readOptions;
    private readonly JsonTypeInfo<TLeft>? _leftTypeInfo;
    private readonly JsonTypeInfo<TRight>? _rightTypeInfo;

    /// <summary>
    /// Initializes a converter that resolves the payload converters from the
    /// <see cref="JsonSerializerOptions"/> in effect at each call.
    /// </summary>
    public EitherJsonConverter()
    {
    }

    /// <summary>Initializes a converter using ambient payload metadata and an explicit read policy.</summary>
    /// <param name="readOptions">The envelope read policy.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    public EitherJsonConverter(UnionJsonReadOptions readOptions)
    {
        UnionJsonReadPolicy.Validate(readOptions);
        _readOptions = readOptions;
    }

    /// <summary>
    /// Initializes a converter bound to source-generated metadata for both alternatives.
    /// </summary>
    /// <param name="leftTypeInfo">The metadata for <typeparamref name="TLeft"/>.</param>
    /// <param name="rightTypeInfo">The metadata for <typeparamref name="TRight"/>.</param>
    /// <exception cref="ArgumentNullException">Either argument is <c>null</c>.</exception>
    public EitherJsonConverter(JsonTypeInfo<TLeft> leftTypeInfo, JsonTypeInfo<TRight> rightTypeInfo)
        : this(leftTypeInfo, rightTypeInfo, UnionJsonReadOptions.None)
    {
    }

    /// <summary>Initializes a converter using source-generated payload metadata and an explicit read policy.</summary>
    /// <param name="leftTypeInfo">Source-generated metadata for <typeparamref name="TLeft"/>.</param>
    /// <param name="rightTypeInfo">Source-generated metadata for <typeparamref name="TRight"/>.</param>
    /// <param name="readOptions">The envelope read policy.</param>
    /// <exception cref="ArgumentNullException">A metadata argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    public EitherJsonConverter(JsonTypeInfo<TLeft> leftTypeInfo, JsonTypeInfo<TRight> rightTypeInfo, UnionJsonReadOptions readOptions)
        : this(readOptions)
    {
        ArgumentNullException.ThrowIfNull(leftTypeInfo);
        ArgumentNullException.ThrowIfNull(rightTypeInfo);
        _leftTypeInfo = leftTypeInfo;
        _rightTypeInfo = rightTypeInfo;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Either<TLeft, TRight> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        writer.WriteStartObject();
        writer.WriteBoolean("isLeft", value.IsLeft);

        if (value.TryGetLeft(out var left))
        {
            writer.WritePropertyName("left");
            JsonPayloadConverter.Write(writer, left, _leftTypeInfo, options);
        }
        else if (value.TryGetRight(out var right))
        {
            writer.WritePropertyName("right");
            JsonPayloadConverter.Write(writer, right, _rightTypeInfo, options);
        }

        writer.WriteEndObject();
    }

    /// <inheritdoc />
    public override Either<TLeft, TRight> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected an Either object, found {reader.TokenType}.");
        }

        bool? isLeft = null;
        var hasLeft = false;
        var hasRight = false;
        TLeft? left = default;
        TRight? right = default;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (isLeft is null)
                {
                    throw new JsonException("The Either object is missing the required 'isLeft' property.");
                }

                if (hasLeft && hasRight)
                {
                    throw new JsonException("The Either object carries both 'left' and 'right'.");
                }

                if (isLeft.Value)
                {
                    return hasLeft
                        ? Either<TLeft, TRight>.Left(left!)
                        : throw new JsonException("The Either object reports Left but carries no 'left'.");
                }

                return hasRight
                    ? Either<TLeft, TRight>.Right(right!)
                    : throw new JsonException("The Either object reports Right but carries no 'right'.");
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException($"Unexpected token {reader.TokenType} while reading an Either.");
            }

            if (reader.ValueTextEquals("isLeft"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, isLeft.HasValue, "isLeft");
                reader.Read();
                isLeft = JsonPayloadConverter.ReadBoolean(ref reader, "isLeft");
            }
            else if (reader.ValueTextEquals("left"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, hasLeft, "left");
                reader.Read();
                left = JsonPayloadConverter.Read(ref reader, _leftTypeInfo, options);
                hasLeft = true;
            }
            else if (reader.ValueTextEquals("right"))
            {
                UnionJsonReadPolicy.CheckDuplicate(_readOptions, hasRight, "right");
                reader.Read();
                right = JsonPayloadConverter.Read(ref reader, _rightTypeInfo, options);
                hasRight = true;
            }
            else
            {
                UnionJsonReadPolicy.CheckUnknown(_readOptions);
                reader.Read();
                reader.Skip();
            }
        }

        throw new JsonException("Unexpected end of JSON while reading an Either.");
    }
}
