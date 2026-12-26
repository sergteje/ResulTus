// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Text.Json;

namespace ResulTus.Serialization;

/// <summary>
/// Registration helpers for the ResulTus System.Text.Json converters.
/// </summary>
public static class ResultJsonSerializerOptionsExtensions
{
    /// <summary>
    /// Registers every ResulTus converter on <paramref name="options"/> and returns the same instance.
    /// </summary>
    /// <param name="options">The options to configure.</param>
    /// <returns>The same <paramref name="options"/> instance, for chaining.</returns>
    /// <remarks>
    /// Call this once, before the options instance is first used: a <see cref="JsonSerializerOptions"/>
    /// becomes read-only after its first serialization, and mutating it afterwards throws
    /// <see cref="InvalidOperationException"/>.
    /// <para>
    /// The converters emit a fixed camelCase shape regardless of
    /// <see cref="JsonSerializerOptions.PropertyNamingPolicy"/>. A wire format is a contract, and letting
    /// ambient options change it would make the same result serialize differently depending on who
    /// serializes it.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    public static JsonSerializerOptions AddResulTusConverters(this JsonSerializerOptions options)
        => options.AddResulTusConverters(strictValidation: false);

    /// <summary>Registers ResulTus converters with optional strict Result envelope validation.</summary>
    /// <param name="options">The options to configure, before their first use.</param>
    /// <param name="strictValidation">Whether to reject duplicate, unknown or contradictory envelope fields.</param>
    /// <returns>The same options instance, for chaining.</returns>
    public static JsonSerializerOptions AddResulTusConverters(this JsonSerializerOptions options, bool strictValidation)
        => options.AddResulTusConverters(strictValidation, ErrorJsonReadOptions.None);

    /// <summary>Registers ResulTus converters with independent Result envelope and Error read policies.</summary>
    /// <param name="options">The options to configure, before their first use.</param>
    /// <param name="strictValidation">Whether to reject duplicate, unknown or contradictory envelope fields.</param>
    /// <param name="errorReadOptions">The read policy for standalone and embedded Error objects.</param>
    /// <returns>The same options instance, for chaining.</returns>
    public static JsonSerializerOptions AddResulTusConverters(
        this JsonSerializerOptions options, bool strictValidation, ErrorJsonReadOptions errorReadOptions)
    {
        ArgumentNullException.ThrowIfNull(options);

        ErrorJsonConverter.ValidateReadOptions(errorReadOptions);

        options.Converters.Add(new ErrorTypeJsonConverter());
        options.Converters.Add(new ErrorJsonConverter(errorReadOptions));
        options.Converters.Add(new UnitResultJsonConverter(strictValidation, errorReadOptions));
        options.Converters.Add(new ResultJsonConverterFactory(strictValidation, errorReadOptions));

        return options;
    }
}
