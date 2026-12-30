// Copyright (c) ResulTus. All rights reserved.

using System.Globalization;
using System.Runtime.ExceptionServices;

namespace ResulTus.Workflow;

/// <summary>Opt-in bounded fan-out with execution-local state, journals and ordered fan-in.</summary>
internal sealed class ParallelNode<TState>(
    int maxConcurrency,
    Func<TState, int, TState> createBranchState,
    Func<TState, IReadOnlyList<TState>, Result<TState>> merge,
    WorkflowNode<TState>[][] branches) : WorkflowNode<TState>
{
    internal override WorkflowObservationOperation ObservationOperation => WorkflowObservationOperation.Parallel;

    internal override async ValueTask<NodeOutcome<TState>> ExecuteAsync(
        TState state,
        CancellationToken cancellationToken,
        List<CompensationEntry<TState>> compensations,
        WorkflowExecutionProgress<TState>? progress,
        WorkflowObservationContext? observation,
        string? path)
    {
        var completed = new BranchRun?[branches.Length];
        var pending = new List<Task<BranchRun>>(Math.Min(maxConcurrency, branches.Length));
        var next = 0;
        var stop = false;

        // Only the scheduler admits work and observes its completion. A branch captures its own
        // exception as data here so every already-started task can be drained, even on cancellation.
        while (true)
        {
            for (var index = pending.Count - 1; index >= 0; index--)
            {
                if (!pending[index].IsCompleted)
                {
                    continue;
                }

                var run = await pending[index].ConfigureAwait(false);
                pending.RemoveAt(index);
                completed[run.Index] = run;
                stop |= run.Fault is not null || !run.Outcome.IsSuccess;
            }

            stop |= cancellationToken.IsCancellationRequested;
            if (!stop && next < branches.Length && pending.Count < maxConcurrency)
            {
                // Starting inline permits asynchronous overlap without scheduling sync work on the pool.
                pending.Add(RunBranchAsync(next++, state, cancellationToken, observation?.CreateBranch(), path));
                continue;
            }

            if (pending.Count == 0)
            {
                break;
            }

            await Task.WhenAny(pending).ConfigureAwait(false);
        }

        // Assemble journals before propagating a failure or invoking the merge. The existing
        // enclosing unwind now gives reverse branch/step order, including partial failed branches.
        foreach (var run in completed)
        {
            if (run is null)
            {
                continue;
            }

            foreach (var entry in run.Compensations)
            {
                compensations.Add(entry.BindState(run.LastState));
            }

            if (run.Observation is not null)
            {
                observation!.AppendBranch(run.Observation);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var run in completed)
        {
            // A thrown exception has precedence over a returned failure. Preserve the original.
            run?.Fault?.Throw();
        }

        Error? primaryError = null;
        List<Error>? secondaryErrors = null;
        foreach (var run in completed)
        {
            if (run is null || run.Outcome.IsSuccess)
            {
                continue;
            }

            if (primaryError is null)
            {
                primaryError = run.Outcome.Error;
            }
            else
            {
                (secondaryErrors ??= []).Add(run.Outcome.Error);
            }

            if (run.Outcome.SecondaryErrors is { Count: > 0 } nested)
            {
                (secondaryErrors ??= []).AddRange(nested);
            }
        }

        if (primaryError is { } primary)
        {
            return NodeOutcome<TState>.Failure(state, primary, secondaryErrors);
        }

        var states = new TState[completed.Length];
        for (var index = 0; index < states.Length; index++)
        {
            states[index] = completed[index]!.Outcome.State;
        }

        // Branch failures never invoke the merge. A failed merge also unwinds all journals.
        var result = merge(state, Array.AsReadOnly(states));
        if (!result.TryGetValue(out var merged, out var error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return NodeOutcome<TState>.Failure(state, error);
        }

        if (progress is not null)
        {
            progress.State = merged!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return NodeOutcome<TState>.Success(merged!);
    }

    private async Task<BranchRun> RunBranchAsync(
        int index,
        TState state,
        CancellationToken cancellationToken,
        WorkflowObservationContext? observation,
        string? path)
    {
        var journal = new List<CompensationEntry<TState>>();
        var progress = new WorkflowExecutionProgress<TState>(state);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress.State = createBranchState(state, index);
            var outcome = await WorkflowExecution<TState>.RunNodesAsync(
                branches[index], progress.State, cancellationToken, journal, progress, observation,
                path is null ? null : path + "/parallel/" + index.ToString(CultureInfo.InvariantCulture) + "/")
                .ConfigureAwait(false);
            return new BranchRun(index, progress.State, outcome, null, journal, observation);
        }
        catch (Exception exception)
        {
            return new BranchRun(index, progress.State, default, ExceptionDispatchInfo.Capture(exception), journal, observation);
        }
    }

    private sealed record BranchRun(
        int Index,
        TState LastState,
        NodeOutcome<TState> Outcome,
        ExceptionDispatchInfo? Fault,
        List<CompensationEntry<TState>> Compensations,
        WorkflowObservationContext? Observation);
}
