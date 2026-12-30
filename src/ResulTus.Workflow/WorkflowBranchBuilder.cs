// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>
/// Configures the steps of a branch inside a workflow. It offers the same step, condition and
/// branching methods as <see cref="WorkflowBuilder{TState}"/>, without a recovery handler.
/// </summary>
/// <typeparam name="TState">The type of the state flowing through the workflow.</typeparam>
public sealed class WorkflowBranchBuilder<TState>
{
    private readonly WorkflowNodeList<TState> _nodes = new();

    internal WorkflowBranchBuilder()
    {
    }

    /// <summary>
    /// Appends a synchronous step.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> Then(Func<TState, Result<TState>> step)
    {
        _nodes.AddThen(step);
        return this;
    }

    /// <summary>
    /// Appends an asynchronous step.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> Then(Func<TState, CancellationToken, Task<Result<TState>>> step)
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
    public WorkflowBranchBuilder<TState> ThenWorkflow(Workflow<TState> workflow)
    {
        _nodes.AddWorkflow(workflow);
        return this;
    }

    /// <summary>
    /// Appends a synchronous step with a synchronous compensation.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <param name="compensation">Undoes the step when the workflow fails after it succeeded.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> ThenCompensated(
        Func<TState, Result<TState>> step,
        Func<TState, Result> compensation)
    {
        _nodes.AddCompensated(step, compensation);
        return this;
    }

    /// <summary>
    /// Appends an asynchronous step with an asynchronous compensation.
    /// </summary>
    /// <param name="step">Transforms the current state and returns the next state or a failure.</param>
    /// <param name="compensation">Undoes the step when the workflow fails after it succeeded.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="step"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> ThenCompensated(
        Func<TState, CancellationToken, Task<Result<TState>>> step,
        Func<TState, CancellationToken, Task<Result>> compensation)
    {
        _nodes.AddCompensated(step, compensation);
        return this;
    }

    /// <summary>
    /// Appends a nested condition that runs only when <paramref name="condition"/> accepts the
    /// current state.
    /// </summary>
    /// <param name="condition">Predicate evaluated on the current state.</param>
    /// <param name="branch">Configures the steps to run when the predicate is <c>true</c>.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="branch"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> When(
        Func<TState, bool> condition,
        Action<WorkflowBranchBuilder<TState>> branch)
    {
        _nodes.AddWhen(condition, branch);
        return this;
    }

    /// <summary>
    /// Appends a nested condition that runs one of two branches depending on the current state.
    /// </summary>
    /// <param name="condition">Predicate evaluated on the current state.</param>
    /// <param name="onTrue">Configures the branch that runs when the predicate is <c>true</c>.</param>
    /// <param name="onFalse">Configures the branch that runs when the predicate is <c>false</c>.</param>
    /// <returns>The same branch builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/>, <paramref name="onTrue"/> or <paramref name="onFalse"/> is <c>null</c>.</exception>
    public WorkflowBranchBuilder<TState> Branch(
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
    /// <returns>The same branch builder, for chaining.</returns>
    /// <remarks>
    /// An initially false predicate succeeds without executing the body. If the predicate remains
    /// true after the maximum, including zero, the loop returns a functional failure with code
    /// <c>Workflow.IterationLimitExceeded</c>. Completed steps share the enclosing compensation stack;
    /// no implicit recovery, retry or parallelism is introduced. Caller cancellation and genuine
    /// exceptions follow the enclosing workflow policy.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="body"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxIterations"/> is negative.</exception>
    public WorkflowBranchBuilder<TState> RepeatWhile(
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
    public WorkflowBranchBuilder<TState> Parallel(
        int maxConcurrency,
        Func<TState, int, TState> createBranchState,
        Func<TState, IReadOnlyList<TState>, Result<TState>> merge,
        params Action<WorkflowBranchBuilder<TState>>[] branches)
    {
        _nodes.AddParallel(maxConcurrency, createBranchState, merge, branches);
        return this;
    }

    internal WorkflowNode<TState>[] Snapshot() => _nodes.Snapshot();
}
