// Copyright (c) ResulTus. All rights reserved.

using System;

namespace ResulTus.Contracts;

internal sealed class ContractRuleConfiguration
{
    private readonly object _gate = new();
    private volatile bool _frozen;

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

    internal void Freeze()
    {
        if (!_frozen)
        {
            lock (_gate)
            {
                _frozen = true;
            }
        }
    }
}
