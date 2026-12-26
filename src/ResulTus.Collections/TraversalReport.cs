// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;

namespace ResulTus.Collections;

/// <summary>A materialized, read-only report of every result in source order.</summary>
/// <typeparam name="TSuccess">The success value type.</typeparam>
/// <typeparam name="TError">The error value type.</typeparam>
/// <remarks>The zero-based position in <see cref="Results"/> is the original source index.
/// The collection is immutable; its payload objects retain their original reference semantics.</remarks>
public sealed class TraversalReport<TSuccess, TError>
{
    internal TraversalReport(List<Result<TSuccess, TError>> results, int successCount)
    {
        Results = results.AsReadOnly();
        SuccessCount = successCount;
    }

    /// <summary>Every outcome, including failures and duplicate values, in source order.</summary>
    public IReadOnlyList<Result<TSuccess, TError>> Results { get; }

    /// <summary>The total number of processed elements.</summary>
    public int ProcessedCount => Results.Count;

    /// <summary>The number of successful outcomes.</summary>
    public int SuccessCount { get; }

    /// <summary>The number of failed outcomes.</summary>
    public int FailureCount => ProcessedCount - SuccessCount;
}
