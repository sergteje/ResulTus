// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Collections;

/// <summary>Opt-in traversal that collects every outcome instead of failing fast.</summary>
public static class ResultTraversalExtensions
{
    /// <summary>Processes the entire source once, preserving each outcome and its index.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <typeparam name="TError">The error value type.</typeparam>
    /// <param name="source">The source to enumerate.</param>
    /// <param name="selector">The fallible projection.</param>
    /// <returns>A materialized report. Exceptions propagate.</returns>
    public static TraversalReport<TSuccess, TError> TraverseAll<TSource, TSuccess, TError>(
        this IEnumerable<TSource> source, Func<TSource, Result<TSuccess, TError>> selector)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        var results = new List<Result<TSuccess, TError>>();
        var succeeded = 0;
        foreach (var element in source)
        {
            var result = selector(element);
            results.Add(result);
            if (result.IsSuccess)
            {
                succeeded++;
            }
        }
        return new TraversalReport<TSuccess, TError>(results, succeeded);
    }

    /// <summary>Processes the entire source once, preserving each value-tier outcome and its index.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <param name="source">The source to enumerate.</param>
    /// <param name="selector">The fallible projection.</param>
    /// <returns>A materialized report. Exceptions propagate.</returns>
    public static TraversalReport<TSuccess, Error> TraverseAll<TSource, TSuccess>(
        this IEnumerable<TSource> source, Func<TSource, Result<TSuccess>> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return TraverseAll<TSource, TSuccess, Error>(source, element => ToTyped(selector(element)));
    }

    /// <summary>Processes the entire async source sequentially, preserving each typed outcome and its index.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <typeparam name="TError">The error value type.</typeparam>
    /// <param name="source">The async source to enumerate.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="cancellationToken">The token passed to the source and projection.</param>
    /// <returns>A materialized report. Exceptions and cancellation propagate, without a partial report.</returns>
    public static Task<TraversalReport<TSuccess, TError>> TraverseAllAsync<TSource, TSuccess, TError>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess, TError>>> selector,
        CancellationToken cancellationToken = default)
        => TraverseAllCoreAsync<TSource, Result<TSuccess, TError>, TSuccess, TError>(
            source, selector, static result => result, cancellationToken);

    /// <summary>Processes the entire async source sequentially, preserving each value-tier outcome and its index.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <param name="source">The async source to enumerate.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="cancellationToken">The token passed to the source and projection.</param>
    /// <returns>A materialized report. Exceptions and cancellation propagate, without a partial report.</returns>
    public static Task<TraversalReport<TSuccess, Error>> TraverseAllAsync<TSource, TSuccess>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess>>> selector,
        CancellationToken cancellationToken = default)
        => TraverseAllCoreAsync<TSource, Result<TSuccess>, TSuccess, Error>(
            source, selector, ToTyped, cancellationToken);

    private static async Task<TraversalReport<TSuccess, TError>> TraverseAllCoreAsync<TSource, TResult, TSuccess, TError>(
        IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<TResult>> selector,
        Func<TResult, Result<TSuccess, TError>> convert,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        cancellationToken.ThrowIfCancellationRequested();
        var results = new List<Result<TSuccess, TError>>();
        var succeeded = 0;

        await foreach (var element in source.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selected = await selector(element, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var result = convert(selected);
            results.Add(result);
            if (result.IsSuccess)
            {
                succeeded++;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new TraversalReport<TSuccess, TError>(results, succeeded);
    }

    private static Result<TSuccess, Error> ToTyped<TSuccess>(Result<TSuccess> result)
        => result.TryGetValue(out var value, out var error)
            ? Result<TSuccess, Error>.Success(value!)
            : Result<TSuccess, Error>.Failure(error);
}
