// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>Mutable node collection shared by the workflow and branch builders.</summary>
internal sealed class WorkflowNodeList<TState>
{
    private readonly List<WorkflowNode<TState>> _nodes = [];

    internal void AddThen(Func<TState, Result<TState>> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        _nodes.Add(new SyncStepNode<TState>(step, compensation: null));
    }

    internal void AddThen(Func<TState, CancellationToken, Task<Result<TState>>> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        _nodes.Add(new AsyncStepNode<TState>(step, compensation: null));
    }

    internal void AddWorkflow(Workflow<TState> workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        if (workflow.HasExecutionPolicy)
        {
            throw new ArgumentException("A composed workflow cannot configure recovery or exceptional compensation.", nameof(workflow));
        }

        workflow.AppendNodesTo(_nodes);
    }

    internal void AddCompensated(
        Func<TState, Result<TState>> step,
        Func<TState, Result> compensation)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(compensation);
        _nodes.Add(new SyncStepNode<TState>(step, compensation));
    }

    internal void AddCompensated(
        Func<TState, CancellationToken, Task<Result<TState>>> step,
        Func<TState, CancellationToken, Task<Result>> compensation)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(compensation);
        _nodes.Add(new AsyncStepNode<TState>(step, compensation));
    }

    internal void AddWhen(Func<TState, bool> condition, Action<WorkflowBranchBuilder<TState>> branch)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(branch);

        var branchBuilder = new WorkflowBranchBuilder<TState>();
        branch(branchBuilder);
        _nodes.Add(new ConditionalNode<TState>(condition, branchBuilder.Snapshot()));
    }

    internal void AddBranch(
        Func<TState, bool> condition,
        Action<WorkflowBranchBuilder<TState>> onTrue,
        Action<WorkflowBranchBuilder<TState>> onFalse)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(onTrue);
        ArgumentNullException.ThrowIfNull(onFalse);

        var trueBuilder = new WorkflowBranchBuilder<TState>();
        onTrue(trueBuilder);
        var falseBuilder = new WorkflowBranchBuilder<TState>();
        onFalse(falseBuilder);
        _nodes.Add(new BranchNode<TState>(condition, trueBuilder.Snapshot(), falseBuilder.Snapshot()));
    }

    internal void AddRepeatWhile(
        Func<TState, bool> condition,
        int maxIterations,
        Action<WorkflowBranchBuilder<TState>> body)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfNegative(maxIterations);
        ArgumentNullException.ThrowIfNull(body);

        var bodyBuilder = new WorkflowBranchBuilder<TState>();
        body(bodyBuilder);
        _nodes.Add(new RepeatWhileNode<TState>(condition, maxIterations, bodyBuilder.Snapshot()));
    }

    internal void AddParallel(
        int maxConcurrency,
        Func<TState, int, TState> createBranchState,
        Func<TState, IReadOnlyList<TState>, Result<TState>> merge,
        Action<WorkflowBranchBuilder<TState>>[] branches)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        ArgumentNullException.ThrowIfNull(createBranchState);
        ArgumentNullException.ThrowIfNull(merge);
        ArgumentNullException.ThrowIfNull(branches);
        if (branches.Length == 0 || Array.Exists(branches, branch => branch is null))
        {
            throw new ArgumentException("At least one non-null branch is required.", nameof(branches));
        }

        // Snapshot the definitions before invoking any configuration callbacks.
        var definitions = (Action<WorkflowBranchBuilder<TState>>[])branches.Clone();
        var plans = new WorkflowNode<TState>[definitions.Length][];
        for (var index = 0; index < plans.Length; index++)
        {
            var builder = new WorkflowBranchBuilder<TState>();
            definitions[index](builder);
            plans[index] = builder.Snapshot();
        }

        _nodes.Add(new ParallelNode<TState>(maxConcurrency, createBranchState, merge, plans));
    }

    internal WorkflowNode<TState>[] Snapshot() => _nodes.ToArray();
}
