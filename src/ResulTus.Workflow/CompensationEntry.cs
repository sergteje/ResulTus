// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>A compensation recorded when a step succeeds, invoked while the workflow unwinds.</summary>
internal readonly struct CompensationEntry<TState>
{
    private readonly Func<TState, Result>? _sync;
    private readonly Func<TState, CancellationToken, Task<Result>>? _async;

    private CompensationEntry(Func<TState, Result> sync)
    {
        _sync = sync;
        _async = null;
    }

    private CompensationEntry(Func<TState, CancellationToken, Task<Result>> async)
    {
        _sync = null;
        _async = async;
    }

    internal static CompensationEntry<TState> FromSync(Func<TState, Result> compensation) => new(compensation);

    internal static CompensationEntry<TState> FromAsync(
        Func<TState, CancellationToken, Task<Result>> compensation) => new(compensation);

    // Bind only on the opt-in parallel path; nested bindings retain their own local state.
    internal CompensationEntry<TState> BindState(TState state)
    {
        var sync = _sync;
        if (sync is not null)
        {
            return FromSync(_ => sync(state));
        }

        var asyncCompensation = _async!;
        return FromAsync((_, token) => asyncCompensation(state, token));
    }

    internal ValueTask<Result> InvokeAsync(TState state, CancellationToken cancellationToken)
    {
        if (_sync is not null)
        {
            return new ValueTask<Result>(_sync(state));
        }

        return new ValueTask<Result>(_async!(state, cancellationToken));
    }
}
