// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;

namespace ResulTus.Contracts;

/// <summary>Contains caller data and a culture for one fluent validation execution.</summary>
/// <typeparam name="TData">The caller data type.</typeparam>
/// <remarks>The context is read-only. Callers must supply immutable or concurrency-safe data.</remarks>
public sealed class ContractValidationContext<TData>
{
    /// <summary>Creates a context without changing the current thread's culture.</summary>
    /// <param name="data">Caller data consumed by opt-in rules.</param>
    /// <param name="culture">The explicit message formatting culture; defaults to invariant culture.</param>
    public ContractValidationContext(TData data, CultureInfo? culture = null)
    {
        Data = data;
        Culture = culture is null ? CultureInfo.InvariantCulture : CultureInfo.ReadOnly((CultureInfo)culture.Clone());
    }

    /// <summary>Gets the caller data.</summary>
    public TData Data { get; }

    /// <summary>Gets the read-only culture snapshot.</summary>
    public CultureInfo Culture { get; }
}
