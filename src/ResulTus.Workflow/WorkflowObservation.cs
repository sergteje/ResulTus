// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>The operation that produced a workflow observation.</summary>
public enum WorkflowObservationOperation
{
    /// <summary>The enclosing workflow execution.</summary>
    Workflow,
    /// <summary>An ordinary forward transformation step.</summary>
    Step,
    /// <summary>A conditional or exclusive branch, including its selected child operations.</summary>
    Branch,
    /// <summary>The compensation of a completed step.</summary>
    Compensation,
    /// <summary>The terminal recovery handler.</summary>
    Recovery,
    /// <summary>An explicitly bounded sequential loop, including its selected body operations.</summary>
    Loop,
    /// <summary>An explicitly bounded fan-out/fan-in node.</summary>
    Parallel
}

/// <summary>The execution phase reported by a workflow observation.</summary>
public enum WorkflowObservationKind
{
    /// <summary>The operation is starting.</summary>
    Started,
    /// <summary>The operation returned success.</summary>
    Succeeded,
    /// <summary>The operation returned a failure result.</summary>
    Failed,
    /// <summary>The operation threw a cancellation exception.</summary>
    Cancelled,
    /// <summary>The operation threw a non-cancellation exception.</summary>
    Faulted
}

/// <summary>State-free structural metadata describing one workflow operation boundary.</summary>
/// <remarks>
/// Paths are stable for repeated executions of the same built structure. The root path is
/// <c>workflow</c>; top-level nodes use zero-based indexes, with branch sides and further indexes
/// appended as <c>1/true/0</c> or <c>1/false/0</c>. Loop body paths include the zero-based iteration,
/// for example <c>1/iteration/0/0</c>. Parallel branch paths include the zero-based branch index,
/// for example <c>1/parallel/0/0</c>; their events can interleave. A compensation reuses its forward step path;
/// recovery uses <c>recovery</c>. Paths are not execution identifiers and may change if nodes are
/// inserted, reordered or removed. No application values, errors, or exceptions are stored.
/// </remarks>
public readonly struct WorkflowObservation
{
    internal WorkflowObservation(string path, WorkflowObservationOperation operation, WorkflowObservationKind kind)
    {
        Path = path;
        Operation = operation;
        Kind = kind;
    }

    /// <summary>Gets the structural path of the operation.</summary>
    public string Path { get; }

    /// <summary>Gets the operation that produced the observation.</summary>
    public WorkflowObservationOperation Operation { get; }

    /// <summary>Gets the phase of the operation.</summary>
    public WorkflowObservationKind Kind { get; }
}
