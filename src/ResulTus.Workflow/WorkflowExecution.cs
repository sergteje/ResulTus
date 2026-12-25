// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Executes a sequential list of nodes and propagates the last successful state.</summary>
internal static class WorkflowExecution<TState>
{
    internal static async ValueTask<NodeOutcome<TState>> RunNodesAsync(
        WorkflowNode<TState>[] nodes,
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress)
    {
        var current = state;
        foreach (var node in nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outcome = await node.ExecuteAsync(current, cancellationToken, compensations, progress).ConfigureAwait(false);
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
}

/// <summary>Tracks the last successful state across nested branches for exceptional unwinding.</summary>
internal sealed class WorkflowExecutionProgress<TState>(TState state)
{
    internal TState State { get; set; } = state;
}
