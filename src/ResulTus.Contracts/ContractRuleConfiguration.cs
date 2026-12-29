// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;

namespace ResulTus.Contracts;

internal sealed class ContractRuleConfiguration
{
    private readonly object _gate = new();
    private volatile bool _frozen;

    // Set only by rule modifiers inside Change's configuration lock.
    internal bool HasRuleDependencies { get; set; }

    internal void Change(Action change)
    {
        lock (_gate)
        {
            if (_frozen)
            {
                throw new InvalidOperationException("Rules cannot be changed after validation has started.");
            }

            change();
        }
    }

    internal void Freeze<T>(IReadOnlyList<IContractRuleChain<T>> chains)
    {
        if (_frozen)
        {
            return;
        }

        lock (_gate)
        {
            if (_frozen)
            {
                return;
            }

            // Evaluation order is already stable. Requiring every dependency to precede its
            // dependent makes self/forward references and cycles impossible without scheduling.
            if (HasRuleDependencies)
            {
                var earlier = new HashSet<string>(StringComparer.Ordinal);
                foreach (var chain in chains)
                {
                    chain.ValidateRuleDependencies(earlier);
                }
            }

            _frozen = true;
        }
    }
}
