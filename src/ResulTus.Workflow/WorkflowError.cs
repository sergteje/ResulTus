// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow;

/// <summary>
/// Describes why a workflow failed: the final <see cref="Error"/> and the errors reported by the
/// compensations that failed while unwinding.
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
    {
        Error = error;
        if (compensationErrors is null || compensationErrors.Count == 0)
        {
            CompensationErrors = Array.Empty<Error>();
            return;
        }

        var copy = new Error[compensationErrors.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = compensationErrors[index];
        }

        CompensationErrors = Array.AsReadOnly(copy);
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
    /// Gets a value indicating whether at least one compensation failed.
    /// </summary>
    public bool HasCompensationErrors => CompensationErrors.Count > 0;
}
