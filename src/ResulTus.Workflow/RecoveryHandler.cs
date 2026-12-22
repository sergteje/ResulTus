// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>A recovery handler captured by the builder, invoked with the last state and primary error.</summary>
internal sealed class RecoveryHandler<TState>
{
    private readonly Func<TState, Error, Result<TState>>? _sync;
    private readonly Func<TState, Error, CancellationToken, Task<Result<TState>>>? _async;

    private RecoveryHandler(Func<TState, Error, Result<TState>> sync)
    {
        _sync = sync;
        _async = null;
    }

    private RecoveryHandler(Func<TState, Error, CancellationToken, Task<Result<TState>>> async)
    {
        _sync = null;
        _async = async;
    }

    internal static RecoveryHandler<TState> FromSync(Func<TState, Error, Result<TState>> handler) => new(handler);

    internal static RecoveryHandler<TState> FromAsync(
        Func<TState, Error, CancellationToken, Task<Result<TState>>> handler) => new(handler);

    internal ValueTask<Result<TState>> InvokeAsync(
        TState state,
        Error error,
        CancellationToken cancellationToken)
    {
        if (_sync is not null)
        {
            return new ValueTask<Result<TState>>(_sync(state, error));
        }

        return new ValueTask<Result<TState>>(_async!(state, error, cancellationToken));
    }
}
