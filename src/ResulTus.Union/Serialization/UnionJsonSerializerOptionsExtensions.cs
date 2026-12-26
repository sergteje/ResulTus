// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace ResulTus.Union.Serialization;

/// <summary>
/// Registration helpers for the ResulTus.Union System.Text.Json converters.
/// </summary>
public static class UnionJsonSerializerOptionsExtensions
{
    /// <summary>
    /// Registers every ResulTus.Union converter on <paramref name="options"/> and returns the same
    /// instance.
    /// </summary>
    /// <param name="options">The options to configure.</param>
    /// <returns>The same <paramref name="options"/> instance, for chaining.</returns>
    /// <remarks>
    /// Call this before the options instance is first used: a
    /// <see cref="JsonSerializerOptions"/> becomes read-only after its first serialization. The
    /// converters emit fixed camelCase property names regardless of
    /// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    public static JsonSerializerOptions AddResulTusUnionConverters(this JsonSerializerOptions options)
        => options.AddResulTusUnionConverters(UnionJsonReadOptions.None);

    /// <summary>Registers Union converters with the specified read policy, preserving the fixed write shape.</summary>
    /// <param name="options">The options to configure before first use.</param>
    /// <param name="readOptions">The envelope read policy.</param>
    /// <returns>The same options instance, for chaining.</returns>
    /// <remarks>Repeated registration with the same policy is harmless; a different policy requires a new options instance.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="readOptions"/> contains unknown bits.</exception>
    /// <exception cref="InvalidOperationException">The options are read-only or a Union factory with a different policy is already registered.</exception>
    public static JsonSerializerOptions AddResulTusUnionConverters(this JsonSerializerOptions options, UnionJsonReadOptions readOptions)
    {
        ArgumentNullException.ThrowIfNull(options);
        UnionJsonReadPolicy.Validate(readOptions);
        if (options.IsReadOnly)
        {
            throw new InvalidOperationException("The JSON serializer options are read-only.");
        }

        foreach (var converter in options.Converters)
        {
            if (converter is UnionJsonConverterFactory factory)
            {
                if (factory.ReadOptions != readOptions)
                {
                    throw new InvalidOperationException("A Union converter factory with a different read policy is already registered.");
                }

                return options;
            }
        }

        options.Converters.Add(new UnionJsonConverterFactory(readOptions));
        return options;
    }
}
