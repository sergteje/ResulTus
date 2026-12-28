// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>A synchronous step node with an optional synchronous compensation.</summary>
internal sealed class SyncStepNode<TState> : WorkflowNode<TState>
{
    private readonly Func<TState, Result<TState>> _step;
    private readonly Func<TState, Result>? _compensation;

    internal SyncStepNode(Func<TState, Result<TState>> step, Func<TState, Result>? compensation)
    {
        _step = step;
        _compensation = compensation;
    }

    internal override ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path)
    {
        var result = _step(state);
        if (!result.TryGetValue(out var nextState, out var error))
        {
            return new ValueTask<NodeOutcome<TState>>(NodeOutcome<TState>.Failure(state, error));
        }

        if (_compensation is not null)
        {
            compensations.Add(CompensationEntry<TState>.FromSync(_compensation));
        }

        return new ValueTask<NodeOutcome<TState>>(NodeOutcome<TState>.Success(nextState!));
    }
}

/// <summary>An asynchronous step node with an optional asynchronous compensation.</summary>
internal sealed class AsyncStepNode<TState> : WorkflowNode<TState>
{
    private readonly Func<TState, CancellationToken, Task<Result<TState>>> _step;
    private readonly Func<TState, CancellationToken, Task<Result>>? _compensation;

    internal AsyncStepNode(
        Func<TState, CancellationToken, Task<Result<TState>>> step,
        Func<TState, CancellationToken, Task<Result>>? compensation)
    {
        _step = step;
        _compensation = compensation;
    }

    internal override async ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path)
    {
        var result = await _step(state, cancellationToken).ConfigureAwait(false);
        if (!result.TryGetValue(out var nextState, out var error))
        {
            return NodeOutcome<TState>.Failure(state, error);
        }

        if (_compensation is not null)
        {
            compensations.Add(CompensationEntry<TState>.FromAsync(_compensation));
        }

        return NodeOutcome<TState>.Success(nextState!);
    }
}

/// <summary>A conditional branch node that runs only when its predicate accepts the state.</summary>
internal sealed class ConditionalNode<TState> : WorkflowNode<TState>
{
    private readonly Func<TState, bool> _condition;
    private readonly WorkflowNode<TState>[] _branch;

    internal ConditionalNode(Func<TState, bool> condition, WorkflowNode<TState>[] branch)
    {
        _condition = condition;
        _branch = branch;
    }

    internal override WorkflowObservationOperation ObservationOperation => WorkflowObservationOperation.Branch;

    internal override ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path)
        => _condition(state)
            ? WorkflowExecution<TState>.RunNodesAsync(_branch, state, cancellationToken, compensations, progress,
                observation, path is null ? null : path + "/true/")
            : new ValueTask<NodeOutcome<TState>>(NodeOutcome<TState>.Success(state));
}

/// <summary>A branching node that selects one of two configured sequences by its predicate.</summary>
internal sealed class BranchNode<TState> : WorkflowNode<TState>
{
    private readonly Func<TState, bool> _condition;
    private readonly WorkflowNode<TState>[] _onTrue;
    private readonly WorkflowNode<TState>[] _onFalse;

    internal BranchNode(
        Func<TState, bool> condition,
        WorkflowNode<TState>[] onTrue,
        WorkflowNode<TState>[] onFalse)
    {
        _condition = condition;
        _onTrue = onTrue;
        _onFalse = onFalse;
    }

    internal override WorkflowObservationOperation ObservationOperation => WorkflowObservationOperation.Branch;

    internal override ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path)
    {
        var condition = _condition(state);
        var selected = condition ? _onTrue : _onFalse;
        return WorkflowExecution<TState>.RunNodesAsync(selected, state, cancellationToken, compensations, progress,
            observation, path is null ? null : path + (condition ? "/true/" : "/false/"));
    }
}
