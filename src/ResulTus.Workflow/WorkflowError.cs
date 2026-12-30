// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>
/// Describes why a workflow failed: the final <see cref="Error"/>, other observed parallel branch
/// failures and errors reported by compensations that failed while unwinding.
/// </summary>
/// <remarks>
/// <see cref="Error"/> is the primary step error, or the recovery error when a recovery handler ran
/// and failed. <see cref="CompensationErrors"/> preserves the order in which the failed
/// compensations executed and is copied at construction, so later changes to the caller's list do
/// not alter the error.
/// </remarks>
public sealed class WorkflowError
{
    /// <summary>
    /// Initializes a new <see cref="WorkflowError"/>.
    /// </summary>
    /// <param name="error">The final error of the workflow.</param>
    /// <param name="compensationErrors">
    /// The errors reported by failed compensations, in execution order; <c>null</c> or an empty list
    /// is stored as an empty list.
    /// </param>
    public WorkflowError(Error error, IReadOnlyList<Error>? compensationErrors = null)
        : this(error, compensationErrors, secondaryErrors: null)
    {
    }

    internal WorkflowError(
        Error error, IReadOnlyList<Error>? compensationErrors, IReadOnlyList<Error>? secondaryErrors)
    {
        Error = error;
        CompensationErrors = Snapshot(compensationErrors);
        SecondaryErrors = Snapshot(secondaryErrors);
    }

    private static IReadOnlyList<Error> Snapshot(IReadOnlyList<Error>? errors)
    {
        if (errors is null || errors.Count == 0)
        {
            return Array.Empty<Error>();
        }

        var copy = new Error[errors.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = errors[index];
        }

        return Array.AsReadOnly(copy);
    }

    /// <summary>
    /// Gets the final error of the workflow.
    /// </summary>
    public Error Error { get; }

    /// <summary>
    /// Gets the errors reported by failed compensations, in execution order.
    /// </summary>
    public IReadOnlyList<Error> CompensationErrors { get; }

    /// <summary>
    /// Gets other returned failures observed in parallel branches, in structural registration order.
    /// Empty for ordinary sequential failures. Compensation failures are separate. If recovery fails,
    /// <see cref="Error"/> contains the recovery error and this list retains the secondary branch failures.
    /// </summary>
    public IReadOnlyList<Error> SecondaryErrors { get; }

    /// <summary>
    /// Gets a value indicating whether at least one compensation failed.
    /// </summary>
    public bool HasCompensationErrors => CompensationErrors.Count > 0;
}
