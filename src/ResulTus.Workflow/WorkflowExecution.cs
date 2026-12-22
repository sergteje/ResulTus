// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Executes a sequential list of nodes and propagates the last successful state.</summary>
internal static class WorkflowExecution<TState>
{
    internal static async ValueTask<NodeOutcome<TState>> RunNodesAsync(
        WorkflowNode<TState>[] nodes,
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations)
    {
        var current = state;
        foreach (var node in nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outcome = await node.ExecuteAsync(current, cancellationToken, compensations).ConfigureAwait(false);
            if (!outcome.IsSuccess)
            {
                return outcome;
            }

            current = outcome.State;
        }

        return NodeOutcome<TState>.Success(current);
    }
}
