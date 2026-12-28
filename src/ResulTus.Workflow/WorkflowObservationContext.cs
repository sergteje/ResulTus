// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Per-execution observation state; never created on the non-observed path.</summary>
internal sealed class WorkflowObservationContext(Action<WorkflowObservation> observer)
{
    private List<string>? _compensationPaths;

    internal void Emit(string path, WorkflowObservationOperation operation, WorkflowObservationKind kind)
    {
        try
        {
            observer(new WorkflowObservation(path, operation, kind));
        }
        catch (Exception)
        {
            // Diagnostics is best effort. A callback fault (including callback-only cancellation)
            // must not change the workflow's result, cancellation or original exception.
        }
    }

    internal void RecordCompensation(string path) => (_compensationPaths ??= []).Add(path);

    internal static WorkflowObservationKind Outcome(bool success)
        => success ? WorkflowObservationKind.Succeeded : WorkflowObservationKind.Failed;

    internal static WorkflowObservationKind Outcome(Exception exception)
        => exception is OperationCanceledException ? WorkflowObservationKind.Cancelled : WorkflowObservationKind.Faulted;

    internal async ValueTask<Result> InvokeCompensationAsync<TState>(
        CompensationEntry<TState> compensation, int index, TState state, CancellationToken cancellationToken)
    {
        var path = _compensationPaths![index];
        const WorkflowObservationOperation operation = WorkflowObservationOperation.Compensation;
        Emit(path, operation, WorkflowObservationKind.Started);
        try
        {
            var result = await compensation.InvokeAsync(state, cancellationToken).ConfigureAwait(false);
            Emit(path, operation, Outcome(result.IsSuccess));
            return result;
        }
        catch (Exception exception)
        {
            Emit(path, operation, Outcome(exception));
            throw;
        }
    }

    internal async ValueTask<Result<TState>> InvokeRecoveryAsync<TState>(
        RecoveryHandler<TState> recovery, TState state, Error error, CancellationToken cancellationToken)
    {
        const string path = "recovery";
        const WorkflowObservationOperation operation = WorkflowObservationOperation.Recovery;
        Emit(path, operation, WorkflowObservationKind.Started);
        try
        {
            var result = await recovery.InvokeAsync(state, error, cancellationToken).ConfigureAwait(false);
            Emit(path, operation, Outcome(result.IsSuccess));
            return result;
        }
        catch (Exception exception)
        {
            Emit(path, operation, Outcome(exception));
            throw;
        }
    }
}
