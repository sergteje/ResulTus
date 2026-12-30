// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Workflow;

/// <summary>
/// A built, immutable workflow over a state of type <typeparamref name="TState"/>.
/// </summary>
/// <typeparam name="TState">The type of the state flowing through the workflow.</typeparam>
/// <remarks>
/// A workflow snapshots its nodes and recovery handler when it is built, so one instance can be
/// reused across executions and shared between callers; every execution keeps its own state and
/// compensation list.
/// </remarks>
public sealed class Workflow<TState>
{
    private readonly WorkflowNode<TState>[] _nodes;
    private readonly RecoveryHandler<TState>? _recovery;
    private readonly ExceptionalCompensationPolicy? _exceptionalCompensation;

    internal Workflow(
        WorkflowNode<TState>[] nodes, RecoveryHandler<TState>? recovery,
        ExceptionalCompensationPolicy? exceptionalCompensation)
    {
        _nodes = nodes;
        _recovery = recovery;
        _exceptionalCompensation = exceptionalCompensation;
    }

    internal bool HasExecutionPolicy => _recovery is not null || _exceptionalCompensation is not null;

    internal void AppendNodesTo(List<WorkflowNode<TState>> nodes) => nodes.AddRange(_nodes);

    /// <summary>
    /// Executes the workflow from <paramref name="initialState"/>.
    /// </summary>
    /// <param name="initialState">The state passed to the first step.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>
    /// A success carrying the final state, or a failure carrying a <see cref="WorkflowError"/> with
    /// the primary error and any compensation errors.
    /// </returns>
    /// <remarks>
    /// Sequential nodes run in registration order; explicit parallel nodes merge independent states.
    /// Nodes update the state on success; the first failure
    /// short-circuits the remaining nodes. On failure, compensations of the steps that succeeded run
    /// in reverse order with the last successful state (branch-local for parallel steps). Returned
    /// compensation failures are collected in execution order; a thrown compensation propagates. When no compensation failed and a recovery
    /// handler is configured, the handler runs with the last successful state and the primary error.
    /// Non-cancellation exceptions and <see cref="OperationCanceledException"/> propagate unchanged
    /// and do not run compensations by default. When the workflow opts into exceptional
    /// compensation, completed steps are compensated before rethrowing the original exception.
    /// </remarks>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    public ValueTask<Result<TState, WorkflowError>> ExecuteAsync(
        TState initialState,
        CancellationToken cancellationToken = default)
        => ExecuteCoreAsync(initialState, cancellationToken, observation: null);

    /// <summary>Executes the workflow while observing operation boundaries without exposing application state.</summary>
    /// <param name="initialState">The state passed to the first step.</param>
    /// <param name="observer">A synchronous, best-effort callback serialized within the execution.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The same result or exception as <see cref="ExecuteAsync"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="observer"/> is null.</exception>
    /// <remarks>
    /// Observer exceptions are ignored, including observer-only cancellation. Callbacks should
    /// return promptly and must be safe to share if used concurrently across executions.
    /// Parallel branch events can interleave; structural paths remain stable. No state, error or
    /// exception payload is delivered to the observer.
    /// </remarks>
    public ValueTask<Result<TState, WorkflowError>> ExecuteObservedAsync(
        TState initialState,
        Action<WorkflowObservation> observer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return ExecuteObservedCoreAsync(initialState, cancellationToken, new WorkflowObservationContext(observer));
    }

    /// <summary>
    /// Executes the workflow and adds metadata-only operation events to the existing ambient
    /// activity when it requests all data.
    /// </summary>
    /// <param name="initialState">The state passed to the first step.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The same result or exception as <see cref="ExecuteAsync"/>.</returns>
    /// <remarks>
    /// The activity is captured at invocation. No activity is created or stopped, no exporter is
    /// required, and no application values are recorded. With no ambient activity or with an
    /// activity that does not request all data, execution uses the ordinary non-observed route.
    /// Use for bounded workflows because events are retained until the activity ends.
    /// </remarks>
    public ValueTask<Result<TState, WorkflowError>> ExecuteWithActivityAsync(
        TState initialState, CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current;
        return activity is { IsAllDataRequested: true }
            ? ExecuteRecordedActivityAsync(initialState, activity, cancellationToken)
            : ExecuteAsync(initialState, cancellationToken);
    }

    // Keep the capturing delegate out of the disabled path; the compiler otherwise allocates
    // its closure even when no activity requests data.
    private ValueTask<Result<TState, WorkflowError>> ExecuteRecordedActivityAsync(
        TState initialState, Activity activity, CancellationToken cancellationToken)
        => ExecuteObservedAsync(initialState, observation => WorkflowActivityObservation.Record(activity, observation),
            cancellationToken);

    private async ValueTask<Result<TState, WorkflowError>> ExecuteObservedCoreAsync(
        TState initialState, CancellationToken cancellationToken, WorkflowObservationContext observation)
    {
        const string path = "workflow";
        observation.Emit(path, WorkflowObservationOperation.Workflow, WorkflowObservationKind.Started);
        try
        {
            var result = await ExecuteCoreAsync(initialState, cancellationToken, observation).ConfigureAwait(false);
            observation.Emit(path, WorkflowObservationOperation.Workflow, WorkflowObservationContext.Outcome(result.IsSuccess));
            return result;
        }
        catch (Exception exception)
        {
            observation.Emit(path, WorkflowObservationOperation.Workflow, WorkflowObservationContext.Outcome(exception));
            throw;
        }
    }

    private async ValueTask<Result<TState, WorkflowError>> ExecuteCoreAsync(
        TState initialState, CancellationToken cancellationToken, WorkflowObservationContext? observation)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compensations = new List<CompensationEntry<TState>>();
        var progress = _exceptionalCompensation is null ? null : new WorkflowExecutionProgress<TState>(initialState);
        NodeOutcome<TState> outcome;
        try
        {
            outcome = await WorkflowExecution<TState>
                .RunNodesAsync(_nodes, initialState, cancellationToken, compensations, progress, observation)
                .ConfigureAwait(false);

            if (progress is not null && outcome.IsSuccess)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        catch (Exception original) when (progress is not null)
        {
            await _exceptionalCompensation!
                .CompensateAsync(progress!.State, compensations, original, observation)
                .ConfigureAwait(false);
            throw;
        }

        if (outcome.IsSuccess)
        {
            return Result<TState, WorkflowError>.Success(outcome.State);
        }

        List<Error>? compensationErrors = null;
        for (var index = compensations.Count - 1; index >= 0; index--)
        {
            var compensationResult = await (observation is null
                ? compensations[index].InvokeAsync(outcome.State, cancellationToken)
                : observation.InvokeCompensationAsync(compensations[index], index, outcome.State, cancellationToken))
                .ConfigureAwait(false);
            if (compensationResult.TryGetError(out var compensationError))
            {
                (compensationErrors ??= []).Add(compensationError);
            }
        }

        if (compensationErrors is { Count: > 0 })
        {
            return Result<TState, WorkflowError>.Failure(new WorkflowError(outcome.Error, compensationErrors, outcome.SecondaryErrors));
        }

        if (_recovery is not null)
        {
            var recoveryResult = await (observation is null
                ? _recovery.InvokeAsync(outcome.State, outcome.Error, cancellationToken)
                : observation.InvokeRecoveryAsync(_recovery, outcome.State, outcome.Error, cancellationToken))
                .ConfigureAwait(false);
            if (recoveryResult.TryGetValue(out var recoveredState, out var recoveryError))
            {
                return Result<TState, WorkflowError>.Success(recoveredState!);
            }

            return Result<TState, WorkflowError>.Failure(new WorkflowError(recoveryError, compensationErrors: null, secondaryErrors: outcome.SecondaryErrors));
        }

        return Result<TState, WorkflowError>.Failure(new WorkflowError(outcome.Error, compensationErrors: null, secondaryErrors: outcome.SecondaryErrors));
    }
}
