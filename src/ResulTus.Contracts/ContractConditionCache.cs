// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace ResulTus.Contracts;

internal sealed class ContractConditionCache
{
    private Dictionary<Delegate, bool>? _cache;

    private readonly object? _context;

    internal ContractConditionCache(bool isSynchronous, object? context = null, CultureInfo? culture = null)
    {
        IsSynchronous = isSynchronous;
        _context = context;
        Culture = culture ?? CultureInfo.InvariantCulture;
    }

    internal CultureInfo Culture { get; }

    internal object? Context => _context;

    internal ContractValidationContext<TData> GetContext<TData>()
        => _context as ContractValidationContext<TData>
            ?? throw new InvalidOperationException("The selected rule requires the matching typed validation context.");

    internal bool IsSynchronous { get; }

    internal bool Evaluate<T>(Func<T, bool> condition, T instance)
    {
        _cache ??= new Dictionary<Delegate, bool>(ReferenceEqualityComparer.Instance);
        if (!_cache.TryGetValue(condition, out bool result))
        {
            result = condition(instance);
            _cache[condition] = result;
        }

        return result;
    }

    internal bool Evaluate<T, TProperty>(Func<T, TProperty, bool> condition, T instance, TProperty value)
    {
        _cache ??= new Dictionary<Delegate, bool>(ReferenceEqualityComparer.Instance);
        if (!_cache.TryGetValue(condition, out bool result))
        {
            result = condition(instance, value);
            _cache[condition] = result;
        }

        return result;
    }
}
