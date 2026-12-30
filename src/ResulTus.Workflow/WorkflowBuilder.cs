// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>
/// Configures a workflow over a state of type <typeparamref name="TState"/>.
/// </summary>
/// <typeparam name="TState">The type of the state flowing through the workflow.</typeparam>
/// <remarks>
/// The builder is mutable and reusable; <see cref="Build"/> snapshots the configured nodes and
/// recovery handler, so later changes to the builder do not affect a workflow that was already
/// built.
/// </remarks>
public sealed class WorkflowBuilder<TState>
{
    private readonly WorkflowNodeList<TState> _nodes = new();
    private RecoveryHandler<TState>? _recovery;
    private ExceptionalCompensationPolicy? _exceptionalCompensation;

    private WorkflowBuilder()
    {
    }

    /// <summary>
    /// Creates a new, empty builder.
    /// </summary>
    /// <returns>A new <see cref="WorkflowBuilder{TState}"/>.</returns>
    public static WorkflowBuilder<TState> Create() => new();

    /// <summary>
    /// Appends a synchronous step.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> Then(Func<TState, Result<TState>> step)
    {
        _nodes.AddThen(step);
        return this;
    }

    /// <summary>
    /// Appends an asynchronous step.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> Then(Func<TState, CancellationToken, Task<Result<TState>>> step)
    {
        _nodes.AddThen(step);
        return this;
    }

    /// <summary>
    /// Appends the immutable sequence of nodes from another workflow over the same state type.
    /// </summary>
    /// <param name="workflow">A built workflow without its own recovery or exceptional compensation policy.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <remarks>
    /// The appended nodes share the enclosing workflow's cancellation, compensation stack and
    /// terminal recovery. The supplied workflow remains unchanged.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="workflow"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="workflow"/> configures its own recovery or exceptional compensation.</exception>
    public WorkflowBuilder<TState> ThenWorkflow(Workflow<TState> workflow)
    {
        _nodes.AddWorkflow(workflow);
        return this;
    }

    /// <summary>
    /// Appends a synchronous step with a synchronous compensation that runs if a later step fails.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <param name="compensation">Undoes the step when the workflow fails after it succeeded.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> ThenCompensated(
        Func<TState, Result<TState>> step,
        Func<TState, Result> compensation)
    {
        _nodes.AddCompensated(step, compensation);
        return this;
    }

    /// <summary>
    /// Appends an asynchronous step with an asynchronous compensation that runs if a later step fails.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <param name="compensation">Undoes the step when the workflow fails after it succeeded.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> ThenCompensated(
        Func<TState, CancellationToken, Task<Result<TState>>> step,
        Func<TState, CancellationToken, Task<Result>> compensation)
    {
        _nodes.AddCompensated(step, compensation);
        return this;
    }

    /// <summary>
    /// Appends a group of steps that runs only when <paramref name="condition"/> accepts the current
    /// state.
    /// </summary>
    /// <param name="condition">Predicate evaluated on the current state.</param>
    /// <param name="branch">Configures the steps to run when the predicate is <c>true</c>.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="branch"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> When(
        Func<TState, bool> condition,
        Action<WorkflowBranchBuilder<TState>> branch)
    {
        _nodes.AddWhen(condition, branch);
        return this;
    }

    /// <summary>
    /// Appends a condition that runs one of two branches depending on the current state.
    /// </summary>
    /// <param name="condition">Predicate evaluated on the current state.</param>
    /// <param name="onTrue">Configures the branch that runs when the predicate is <c>true</c>.</param>
    /// <param name="onFalse">Configures the branch that runs when the predicate is <c>false</c>.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/>, <paramref name="onTrue"/> or <paramref name="onFalse"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> Branch(
        Func<TState, bool> condition,
        Action<WorkflowBranchBuilder<TState>> onTrue,
        Action<WorkflowBranchBuilder<TState>> onFalse)
    {
        _nodes.AddBranch(condition, onTrue, onFalse);
        return this;
    }

    /// <summary>
    /// Appends a bounded sequential loop that runs its body while the condition accepts the current state.
    /// </summary>
    /// <param name="condition">Predicate evaluated on the current state before each possible iteration.</param>
    /// <param name="maxIterations">The nonnegative maximum number of body executions.</param>
    /// <param name="body">Configures the body once; its immutable nodes are reused for every iteration.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <remarks>
    /// An initially false predicate succeeds without executing the body. If the predicate remains
    /// true after the maximum, including zero, the loop returns a functional failure with code
    /// <c>Workflow.IterationLimitExceeded</c>. Completed steps share the enclosing compensation stack;
    /// no implicit recovery, retry or parallelism is introduced. Caller cancellation and genuine
    /// exceptions follow the enclosing workflow policy.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="body"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxIterations"/> is negative.</exception>
    public WorkflowBuilder<TState> RepeatWhile(
        Func<TState, bool> condition,
        int maxIterations,
        Action<WorkflowBranchBuilder<TState>> body)
    {
        _nodes.AddRepeatWhile(condition, maxIterations, body);
        return this;
    }

    /// <summary>Appends independent branches with bounded asynchronous concurrency and an ordered merge.</summary>
    /// <param name="maxConcurrency">The positive maximum active branch count for this node.</param>
    /// <param name="createBranchState">Creates a separate state or immutable input from the enclosing state and zero-based branch index.</param>
    /// <param name="merge">Combines the original state and successful branch states in registration order.</param>
    /// <param name="branches">Configures each branch once; at least one branch is required.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <remarks>
    /// Failure stops new admission when observed; started branches drain before compensation.
    /// Merge runs exactly once if all branches succeed. The limit is per node; synchronous steps
    /// are not moved to background threads. Branches must not share mutable state or resources.
    /// Compensation uses each branch's final successful state in reverse branch/step order.
    /// Cancellation and exceptions retain the enclosing exceptional compensation policy.
    /// No atomic rollback or forced interruption is promised.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A delegate or the branch array is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxConcurrency"/> is not positive.</exception>
    /// <exception cref="ArgumentException">No branches or a null branch is supplied.</exception>
    public WorkflowBuilder<TState> Parallel(
        int maxConcurrency,
        Func<TState, int, TState> createBranchState,
        Func<TState, IReadOnlyList<TState>, Result<TState>> merge,
        params Action<WorkflowBranchBuilder<TState>>[] branches)
    {
        _nodes.AddParallel(maxConcurrency, createBranchState, merge, branches);
        return this;
    }

    /// <summary>
    /// Configures a synchronous recovery handler that runs after a step failure when no compensation
    /// failed.
    /// </summary>
    /// <param name="handler">Receives the last successful state and the primary error; returns the recovered state or a failure.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> Recover(Func<TState, Error, Result<TState>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _recovery = RecoveryHandler<TState>.FromSync(handler);
        return this;
    }

    /// <summary>
    /// Configures an asynchronous recovery handler that runs after a step failure when no
    /// compensation failed.
    /// </summary>
    /// <param name="handler">Receives the last successful state, the primary error and the cancellation token; returns the recovered state or a failure.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is <c>null</c>.</exception>
    public WorkflowBuilder<TState> Recover(Func<TState, Error, CancellationToken, Task<Result<TState>>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _recovery = RecoveryHandler<TState>.FromAsync(handler);
        return this;
    }

    /// <summary>
    /// Opts into compensating completed steps when forward execution throws or is canceled.
    /// </summary>
    /// <param name="cleanupTimeout">Positive finite duration of the shared, independent cleanup token.</param>
    /// <param name="reportFailure">
    /// Optional observer called with the primary exception and either a compensation Error or
    /// a compensation exception (including timeout or cancellation callback failure). A callback
    /// that finishes after cleanup may report its failure later on the timer thread. Observer
    /// exceptions are ignored to preserve the primary exception.
    /// </param>
    /// <param name="timeProvider">Optional clock for the cleanup token, defaulting to system time.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <remarks>
    /// The deadline is cooperative; synchronous or non-cooperative compensations cannot be
    /// forcibly interrupted. The original exception is rethrown, and recovery is not invoked.
    /// Returned Result failures retain their existing contract.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="cleanupTimeout"/> is invalid.</exception>
    public WorkflowBuilder<TState> CompensateOnExceptionalTermination(
        TimeSpan cleanupTimeout,
        Action<Exception, Error?, Exception?>? reportFailure = null,
        TimeProvider? timeProvider = null)
    {
        if (cleanupTimeout <= TimeSpan.Zero || cleanupTimeout.TotalMilliseconds > uint.MaxValue - 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cleanupTimeout));
        }

        _exceptionalCompensation = new ExceptionalCompensationPolicy(
            cleanupTimeout, reportFailure, timeProvider ?? TimeProvider.System);
        return this;
    }

    /// <summary>
    /// Builds an immutable workflow with a snapshot of the configured nodes and recovery handler.
    /// </summary>
    /// <returns>A new <see cref="Workflow{TState}"/>.</returns>
    public Workflow<TState> Build() => new(_nodes.Snapshot(), _recovery, _exceptionalCompensation);
}
