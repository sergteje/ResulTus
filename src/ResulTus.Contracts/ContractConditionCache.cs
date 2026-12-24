// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;

namespace ResulTus.Contracts;

internal sealed class ContractConditionCache
{
    private Dictionary<Delegate, bool>? _cache;

    internal ContractConditionCache(bool isSynchronous) => IsSynchronous = isSynchronous;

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
