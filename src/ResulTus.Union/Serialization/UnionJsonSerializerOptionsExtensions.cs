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
    /// Call this once, before the options instance is first used: a
    /// <see cref="JsonSerializerOptions"/> becomes read-only after its first serialization. The
    /// converters emit fixed camelCase property names regardless of
    /// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    public static JsonSerializerOptions AddResulTusUnionConverters(this JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Converters.Add(new UnionJsonConverterFactory());
        return options;
    }
}
