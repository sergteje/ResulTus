// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>The outcome of executing one node: the updated state on success or the last state and error on failure.</summary>
internal readonly struct NodeOutcome<TState>
{
    private NodeOutcome(bool isSuccess, TState state, Error error, IReadOnlyList<Error>? secondaryErrors = null)
    {
        IsSuccess = isSuccess;
        State = state;
        Error = error;
        SecondaryErrors = secondaryErrors;
    }

    /// <summary>Gets a value indicating whether the node succeeded.</summary>
    internal bool IsSuccess { get; }

    /// <summary>Gets the new state on success or the last successful state on failure.</summary>
    internal TState State { get; }

    /// <summary>Gets the failure error when <see cref="IsSuccess"/> is <c>false</c>.</summary>
    internal Error Error { get; }

    /// <summary>Additional returned failures in structural registration order.</summary>
    internal IReadOnlyList<Error>? SecondaryErrors { get; }

    internal static NodeOutcome<TState> Success(TState state) => new(true, state, default);

    internal static NodeOutcome<TState> Failure(TState lastState, Error error, IReadOnlyList<Error>? secondaryErrors = null)
        => new(false, lastState, error, secondaryErrors);
}

/// <summary>One executable node of a built workflow.</summary>
internal abstract class WorkflowNode<TState>
{
    internal abstract ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path);

    internal virtual WorkflowObservationOperation ObservationOperation => WorkflowObservationOperation.Step;
}
