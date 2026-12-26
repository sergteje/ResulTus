// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Creates the closed converters for <see cref="Option{T}"/>, <see cref="Either{TLeft, TRight}"/>
/// and <see cref="Union{T1, T2}"/>.
/// </summary>
/// <remarks>
/// All three types are open generics, so System.Text.Json needs a factory to close the converter per
/// type argument. This is the ambient-options path; the alternative for Native AOT is constructing
/// the closed converter directly with the <see cref="System.Text.Json.Serialization.Metadata.JsonTypeInfo{T}"/>
/// a source-generated <see cref="JsonSerializerContext"/> emits.
/// </remarks>
public sealed class UnionJsonConverterFactory : JsonConverterFactory
{
    internal UnionJsonReadOptions ReadOptions { get; }

    /// <summary>Initializes the compatible Union converter factory.</summary>
    public UnionJsonConverterFactory()
    {
    }

    /// <summary>Initializes the factory with a per-converter envelope read policy.</summary>
    /// <param name="readOptions">The read policy applied to Option, Either and Union converters.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    public UnionJsonConverterFactory(UnionJsonReadOptions readOptions)
    {
        UnionJsonReadPolicy.Validate(readOptions);
        ReadOptions = readOptions;
    }

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);

        if (!typeToConvert.IsGenericType)
        {
            return false;
        }

        var definition = typeToConvert.GetGenericTypeDefinition();
        return definition == typeof(Option<>)
            || definition == typeof(Either<,>)
            || definition == typeof(Union<,>);
    }

    /// <inheritdoc />
    [UnconditionalSuppressMessage(
        "Aot",
        "IL3050:RequiresDynamicCode",
        Justification = "Closing the converter over the type arguments is the only way to serialize an open generic; Native AOT callers construct the closed converter with JsonTypeInfo metadata, as documented on the converters.")]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "The closed converter type is built from the union type and its type arguments only, and exposes public constructors for the read policy; no application members are reflected over.")]
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(typeToConvert);

        var typeArguments = typeToConvert.GetGenericArguments();
        var definition = typeToConvert.GetGenericTypeDefinition();

        Type converterType;
        if (definition == typeof(Option<>))
        {
            converterType = typeof(OptionJsonConverter<>).MakeGenericType(typeArguments[0]);
        }
        else if (definition == typeof(Either<,>))
        {
            converterType = typeof(EitherJsonConverter<,>).MakeGenericType(typeArguments[0], typeArguments[1]);
        }
        else
        {
            converterType = typeof(UnionJsonConverter<,>).MakeGenericType(typeArguments[0], typeArguments[1]);
        }

        return ReadOptions == UnionJsonReadOptions.None
            ? (JsonConverter)Activator.CreateInstance(converterType)!
            : (JsonConverter)Activator.CreateInstance(converterType, ReadOptions)!;
    }
}
