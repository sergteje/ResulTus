// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;

namespace ResulTus.Workflow;

/// <summary>Executes a sequential list of nodes and propagates the last successful state.</summary>
internal static class WorkflowExecution<TState>
{
    internal static async ValueTask<NodeOutcome<TState>> RunNodesAsync(
        WorkflowNode<TState>[] nodes,
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? prefix = null)
    {
        var current = state;
        for (var index = 0; index < nodes.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = nodes[index];
            var outcome = await (observation is null
                ? node.ExecuteAsync(current, cancellationToken, compensations, progress, null, null)
                : ObserveNodeAsync(node, current, cancellationToken, compensations, progress, observation,
                    prefix + index.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
            if (!outcome.IsSuccess)
            {
                return outcome;
            }

            current = outcome.State;
            if (progress is not null)
            {
                progress.State = current;
            }
        }

        return NodeOutcome<TState>.Success(current);
    }

    private static async ValueTask<NodeOutcome<TState>> ObserveNodeAsync(
        WorkflowNode<TState> node, TState state, CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations, WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext observation, string path)
    {
        var operation = node.ObservationOperation;
        var before = compensations.Count;
        observation.Emit(path, operation, WorkflowObservationKind.Started);
        try
        {
            var outcome = await node.ExecuteAsync(state, cancellationToken, compensations, progress, observation, path)
                .ConfigureAwait(false);
            // Branch children record their own paths; only a successfully completed step with a
            // compensation adds a path here. Keep this list solely in the opt-in execution.
            if (operation == WorkflowObservationOperation.Step && compensations.Count > before)
            {
                observation.RecordCompensation(path);
            }

            observation.Emit(path, operation, WorkflowObservationContext.Outcome(outcome.IsSuccess));
            return outcome;
        }
        catch (Exception exception)
        {
            observation.Emit(path, operation, WorkflowObservationContext.Outcome(exception));
            throw;
        }
    }
}

/// <summary>Tracks the last successful state across nested branches for exceptional unwinding.</summary>
internal sealed class WorkflowExecutionProgress<TState>(TState state)
{
    internal TState State { get; set; } = state;
}
