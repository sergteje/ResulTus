// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace ResulTus.Contracts;

internal sealed class ContractConditionCache
{
    private Dictionary<Delegate, bool>? _modelCache;

    private readonly object? _context;

    internal ContractConditionCache(bool isSynchronous, object? context = null, CultureInfo? culture = null,
        ContractPathSelection? selection = null, string selectionPrefix = "")
    {
        IsSynchronous = isSynchronous;
        _context = context;
        Culture = culture ?? CultureInfo.InvariantCulture;
        Selection = selection;
        _selectionPrefix = selectionPrefix;
    }

    private readonly string _selectionPrefix;
    internal ContractPathSelection? Selection { get; }

    internal string SelectionPath(string path)
        => Selection is null ? string.Empty : ContractPropertyPath.Combine(_selectionPrefix, path);

    internal CultureInfo Culture { get; }

    internal object? Context => _context;

    internal ContractValidationContext<TData> GetContext<TData>()
        => _context as ContractValidationContext<TData>
            ?? throw new InvalidOperationException("The selected rule requires the matching typed validation context.");

    internal bool IsSynchronous { get; }

    internal bool Evaluate<T>(Func<T, bool> condition, T instance)
    {
        _modelCache ??= new Dictionary<Delegate, bool>(ReferenceEqualityComparer.Instance);
        if (!_modelCache.TryGetValue(condition, out bool result))
        {
            result = condition(instance);
            _modelCache[condition] = result;
        }

        return result;
    }

    // The caller owns a cache for the individual property chain, whose getter is evaluated once.
    internal static bool EvaluateValue<T, TProperty>(
        ref Dictionary<Delegate, bool>? cache, Func<T, TProperty, bool> condition, T instance, TProperty value)
    {
        cache ??= new Dictionary<Delegate, bool>(ReferenceEqualityComparer.Instance);
        if (!cache.TryGetValue(condition, out bool result))
        {
            result = condition(instance, value);
            cache[condition] = result;
        }

        return result;
    }
}
