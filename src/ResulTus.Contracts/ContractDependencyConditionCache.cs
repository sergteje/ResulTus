// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace ResulTus.Contracts;

internal enum ContractDependencyDecision
{
    Ready,
    PrerequisiteFailed,
    PrerequisiteUnavailable
}

// Created only for validators configured with explicit identities or dependencies.
// A nested validator (and each collection element) gets its own execution-local ledger.
internal sealed class ContractDependencyConditionCache(
    bool isSynchronous, object? context, CultureInfo? culture, ContractPathSelection? selection, string selectionPrefix)
    : ContractConditionCache(isSynchronous, context, culture, selection, selectionPrefix)
{
    private Dictionary<string, bool>? _outcomes;

    internal ContractDependencyDecision Check(IReadOnlyList<string>? prerequisites)
    {
        if (prerequisites is null)
        {
            return ContractDependencyDecision.Ready;
        }

        bool unavailable = false;
        foreach (string prerequisite in prerequisites)
        {
            if (_outcomes is null || !_outcomes.TryGetValue(prerequisite, out bool passed))
            {
                unavailable = true;
            }
            else if (!passed)
            {
                return ContractDependencyDecision.PrerequisiteFailed;
            }
        }

        return unavailable ? ContractDependencyDecision.PrerequisiteUnavailable : ContractDependencyDecision.Ready;
    }

    internal void Record(string? id, bool passed)
    {
        if (id is null)
        {
            return;
        }

        _outcomes ??= new Dictionary<string, bool>(StringComparer.Ordinal);
        _outcomes.Add(id, passed);
    }
}
