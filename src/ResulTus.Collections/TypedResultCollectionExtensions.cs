// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ResulTus.Collections;

/// <summary>
/// Collection-level operations over sequences, arrays and read-only lists of
/// <see cref="Result{TSuccess, TError}"/>.
/// </summary>
/// <remarks>
/// Mirrors the <see cref="Result{T}"/> collection operators without dropping the typed error.
/// Fail-fast operations stop at the first failure and preserve its exact typed error, even when it
/// is <c>null</c>. Partition visits all outcomes, keeping successes and failures in source order.
/// The materializing operations return exactly sized arrays; the
/// internal buffering used to build it is either an indexed write straight into that array or a rented
/// <see cref="ArrayPool{T}"/> buffer that is always returned.
/// </remarks>
public static class TypedResultCollectionExtensions
{
    /// <summary>
    /// Collects every success value in enumeration order, or fails with the first typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="results">The results to sequence.</param>
    /// <returns>A success holding the values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Sequence<TSuccess, TError>(
        this IEnumerable<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var clearOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TSuccess>();
        var buffer = ArrayPool<TSuccess>.Shared.Rent(InitialCapacity(results));
        var count = 0;

        try
        {
            foreach (var result in results)
            {
                result.Deconstruct(out var isSuccess, out var value, out var error);
                if (!isSuccess)
                {
                    return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
                }

                if (count == buffer.Length)
                {
                    buffer = Grow(buffer, count, clearOnReturn);
                }

                buffer[count++] = value!;
            }

            var values = new TSuccess[count];
            Array.Copy(buffer, values, count);
            return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
        }
        finally
        {
            ArrayPool<TSuccess>.Shared.Return(buffer, clearOnReturn);
        }
    }

    /// <summary>
    /// Maps each source element to a typed result and collects every success value in order,
    /// or fails with the first typed error.
    /// </summary>
    /// <typeparam name="TSource">The type of the source elements.</typeparam>
    /// <typeparam name="TSuccess">The type of the mapped success values.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="source">The elements to traverse.</param>
    /// <param name="selector">Projection applied to each element. Never invoked after the first failure.</param>
    /// <returns>A success holding the mapped values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="selector"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Traverse<TSource, TSuccess, TError>(
        this IEnumerable<TSource> source,
        Func<TSource, Result<TSuccess, TError>> selector)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);

        var clearOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TSuccess>();
        var buffer = ArrayPool<TSuccess>.Shared.Rent(InitialCapacity(source));
        var count = 0;

        try
        {
            foreach (var element in source)
            {
                selector(element).Deconstruct(out var isSuccess, out var value, out var error);
                if (!isSuccess)
                {
                    return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
                }

                if (count == buffer.Length)
                {
                    buffer = Grow(buffer, count, clearOnReturn);
                }

                buffer[count++] = value!;
            }

            var values = new TSuccess[count];
            Array.Copy(buffer, values, count);
            return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
        }
        finally
        {
            ArrayPool<TSuccess>.Shared.Return(buffer, clearOnReturn);
        }
    }

    /// <summary>
    /// Folds the success values into an accumulator, or fails with the first typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <typeparam name="TAcc">The type of the accumulator.</typeparam>
    /// <param name="results">The results to fold.</param>
    /// <param name="seed">The initial accumulator.</param>
    /// <param name="accumulate">Folding function. Never invoked after the first failure.</param>
    /// <returns>A success holding the final accumulator, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> or <paramref name="accumulate"/> is <c>null</c>.</exception>
    public static Result<TAcc, TError> Fold<TSuccess, TError, TAcc>(
        this IEnumerable<Result<TSuccess, TError>> results,
        TAcc seed,
        Func<TAcc, TSuccess, TAcc> accumulate)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(accumulate);

        var accumulator = seed;
        foreach (var result in results)
        {
            result.Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<TAcc, TError>.Failure(error!);
            }

            accumulator = accumulate(accumulator, value!);
        }

        return Result<TAcc, TError>.Success(accumulator);
    }

    /// <summary>
    /// Sequences successful typed results from an array into a materialized read-only list.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="results">The results to sequence.</param>
    /// <returns>A success holding the values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Sequence<TSuccess, TError>(
        this Result<TSuccess, TError>[] results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var values = new TSuccess[results.Length];
        for (var index = 0; index < results.Length; index++)
        {
            results[index].Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
            }

            values[index] = value!;
        }

        return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
    }

    /// <summary>
    /// Sequences successful typed results from a read-only list into a materialized read-only list.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="results">The results to sequence.</param>
    /// <returns>A success holding the values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Sequence<TSuccess, TError>(
        this IReadOnlyList<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var length = results.Count;
        var values = new TSuccess[length];
        for (var index = 0; index < length; index++)
        {
            results[index].Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
            }

            values[index] = value!;
        }

        return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
    }

    /// <summary>
    /// Maps every element in an array to a typed result and sequences the successful values.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The type of each mapped success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="source">The source values to traverse.</param>
    /// <param name="selector">The operation applied to each source value. It stops at the first failure.</param>
    /// <returns>A success holding the mapped values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="selector"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Traverse<TSource, TSuccess, TError>(
        this TSource[] source,
        Func<TSource, Result<TSuccess, TError>> selector)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);

        var values = new TSuccess[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            selector(source[index]).Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
            }

            values[index] = value!;
        }

        return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
    }

    /// <summary>
    /// Maps every element in a read-only list to a typed result and sequences the successful values.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The type of each mapped success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <param name="source">The source values to traverse.</param>
    /// <param name="selector">The operation applied to each source value. It stops at the first failure.</param>
    /// <returns>A success holding the mapped values in order, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="selector"/> is <c>null</c>.</exception>
    public static Result<IReadOnlyList<TSuccess>, TError> Traverse<TSource, TSuccess, TError>(
        this IReadOnlyList<TSource> source,
        Func<TSource, Result<TSuccess, TError>> selector)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);

        var length = source.Count;
        var values = new TSuccess[length];
        for (var index = 0; index < length; index++)
        {
            selector(source[index]).Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<IReadOnlyList<TSuccess>, TError>.Failure(error!);
            }

            values[index] = value!;
        }

        return Result<IReadOnlyList<TSuccess>, TError>.Success(values);
    }

    /// <summary>
    /// Folds successful typed results from an array into an accumulator, or returns the first failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <typeparam name="TAcc">The type of the accumulator.</typeparam>
    /// <param name="results">The results to fold.</param>
    /// <param name="seed">The initial accumulator.</param>
    /// <param name="accumulate">The operation applied to each success value. It stops at the first failure.</param>
    /// <returns>The final accumulator, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> or <paramref name="accumulate"/> is <c>null</c>.</exception>
    public static Result<TAcc, TError> Fold<TSuccess, TError, TAcc>(
        this Result<TSuccess, TError>[] results,
        TAcc seed,
        Func<TAcc, TSuccess, TAcc> accumulate)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(accumulate);

        var accumulator = seed;
        for (var index = 0; index < results.Length; index++)
        {
            results[index].Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<TAcc, TError>.Failure(error!);
            }

            accumulator = accumulate(accumulator, value!);
        }

        return Result<TAcc, TError>.Success(accumulator);
    }

    /// <summary>
    /// Folds successful typed results from a read-only list into an accumulator, or returns the first failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error value.</typeparam>
    /// <typeparam name="TAcc">The type of the accumulator.</typeparam>
    /// <param name="results">The results to fold.</param>
    /// <param name="seed">The initial accumulator.</param>
    /// <param name="accumulate">The operation applied to each success value. It stops at the first failure.</param>
    /// <returns>The final accumulator, or the first failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> or <paramref name="accumulate"/> is <c>null</c>.</exception>
    public static Result<TAcc, TError> Fold<TSuccess, TError, TAcc>(
        this IReadOnlyList<Result<TSuccess, TError>> results,
        TAcc seed,
        Func<TAcc, TSuccess, TAcc> accumulate)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(accumulate);

        var accumulator = seed;
        for (var index = 0; index < results.Count; index++)
        {
            results[index].Deconstruct(out var isSuccess, out var value, out var error);
            if (!isSuccess)
            {
                return Result<TAcc, TError>.Failure(error!);
            }

            accumulator = accumulate(accumulator, value!);
        }

        return Result<TAcc, TError>.Success(accumulator);
    }

    /// <summary>
    /// Splits the sequence into its success values and its errors, preserving order.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to partition.</param>
    /// <returns>Two exactly sized arrays: the success values and the errors.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static (TSuccess[] Successes, TError[] Failures) Partition<TSuccess, TError>(this IEnumerable<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var capacity = InitialCapacity(results);

        var clearOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TSuccess>();
        var clearErrorsOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TError>();
        var successBuffer = ArrayPool<TSuccess>.Shared.Rent(capacity);
        TError[]? failureBuffer = null;
        var successCount = 0;
        var failureCount = 0;

        try
        {
            // Rented inside the guarded region so a failure here still returns successBuffer.
            failureBuffer = ArrayPool<TError>.Shared.Rent(capacity);

            foreach (var result in results)
            {
                result.Deconstruct(out var isSuccess, out var value, out var error);
                if (isSuccess)
                {
                    if (successCount == successBuffer.Length)
                    {
                        successBuffer = Grow(successBuffer, successCount, clearOnReturn);
                    }

                    successBuffer[successCount++] = value!;
                }
                else
                {
                    if (failureCount == failureBuffer.Length)
                    {
                        failureBuffer = Grow(failureBuffer, failureCount, clearErrorsOnReturn);
                    }

                    failureBuffer[failureCount++] = error!;
                }
            }

            var successes = successCount == 0 ? Array.Empty<TSuccess>() : new TSuccess[successCount];
            Array.Copy(successBuffer, successes, successCount);
            var failures = failureCount == 0 ? Array.Empty<TError>() : new TError[failureCount];
            Array.Copy(failureBuffer, failures, failureCount);
            return (successes, failures);
        }
        finally
        {
            ArrayPool<TSuccess>.Shared.Return(successBuffer, clearOnReturn);
            if (failureBuffer is not null)
            {
                ArrayPool<TError>.Shared.Return(failureBuffer, clearErrorsOnReturn);
            }
        }
    }

    /// <summary>
    /// Splits an array of results into success values and errors, preserving order.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to partition.</param>
    /// <returns>Two arrays containing all successes and failures in source order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static (TSuccess[] Successes, TError[] Failures) Partition<TSuccess, TError>(this Result<TSuccess, TError>[] results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var capacity = results.Length;
        if (capacity == 0)
        {
            return (Array.Empty<TSuccess>(), Array.Empty<TError>());
        }

        var clearOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TSuccess>();
        var clearErrorsOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TError>();
        var successBuffer = ArrayPool<TSuccess>.Shared.Rent(capacity);
        TError[]? failureBuffer = null;
        var successCount = 0;
        var failureCount = 0;

        try
        {
            // Rented inside the guarded region so a failure here still returns successBuffer.
            failureBuffer = ArrayPool<TError>.Shared.Rent(capacity);

            for (var index = 0; index < capacity; index++)
            {
                results[index].Deconstruct(out var isSuccess, out var value, out var error);
                if (isSuccess)
                {
                    if (successCount == successBuffer.Length)
                    {
                        successBuffer = Grow(successBuffer, successCount, clearOnReturn);
                    }

                    successBuffer[successCount++] = value!;
                }
                else
                {
                    if (failureCount == failureBuffer.Length)
                    {
                        failureBuffer = Grow(failureBuffer, failureCount, clearErrorsOnReturn);
                    }

                    failureBuffer[failureCount++] = error!;
                }
            }

            var successes = successCount == 0 ? Array.Empty<TSuccess>() : new TSuccess[successCount];
            Array.Copy(successBuffer, successes, successCount);
            var failures = failureCount == 0 ? Array.Empty<TError>() : new TError[failureCount];
            Array.Copy(failureBuffer, failures, failureCount);
            return (successes, failures);
        }
        finally
        {
            ArrayPool<TSuccess>.Shared.Return(successBuffer, clearOnReturn);
            if (failureBuffer is not null)
            {
                ArrayPool<TError>.Shared.Return(failureBuffer, clearErrorsOnReturn);
            }
        }
    }

    /// <summary>
    /// Splits a read-only list of results into success values and errors, preserving order.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to partition.</param>
    /// <returns>Two arrays containing all successes and failures in source order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static (TSuccess[] Successes, TError[] Failures) Partition<TSuccess, TError>(this IReadOnlyList<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var capacity = results.Count;
        if (capacity == 0)
        {
            return (Array.Empty<TSuccess>(), Array.Empty<TError>());
        }

        var clearOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TSuccess>();
        var clearErrorsOnReturn = RuntimeHelpers.IsReferenceOrContainsReferences<TError>();
        var successBuffer = ArrayPool<TSuccess>.Shared.Rent(capacity);
        TError[]? failureBuffer = null;
        var successCount = 0;
        var failureCount = 0;

        try
        {
            // Rented inside the guarded region so a failure here still returns successBuffer.
            failureBuffer = ArrayPool<TError>.Shared.Rent(capacity);

            for (var index = 0; index < capacity; index++)
            {
                results[index].Deconstruct(out var isSuccess, out var value, out var error);
                if (isSuccess)
                {
                    if (successCount == successBuffer.Length)
                    {
                        successBuffer = Grow(successBuffer, successCount, clearOnReturn);
                    }

                    successBuffer[successCount++] = value!;
                }
                else
                {
                    if (failureCount == failureBuffer.Length)
                    {
                        failureBuffer = Grow(failureBuffer, failureCount, clearErrorsOnReturn);
                    }

                    failureBuffer[failureCount++] = error!;
                }
            }

            var successes = successCount == 0 ? Array.Empty<TSuccess>() : new TSuccess[successCount];
            Array.Copy(successBuffer, successes, successCount);
            var failures = failureCount == 0 ? Array.Empty<TError>() : new TError[failureCount];
            Array.Copy(failureBuffer, failures, failureCount);
            return (successes, failures);
        }
        finally
        {
            ArrayPool<TSuccess>.Shared.Return(successBuffer, clearOnReturn);
            if (failureBuffer is not null)
            {
                ArrayPool<TError>.Shared.Return(failureBuffer, clearErrorsOnReturn);
            }
        }
    }

    /// <summary>
    /// Determines whether every element succeeded. An empty sequence returns <c>true</c>.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <returns><c>true</c> when no element failed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool AllSucceeded<TSuccess, TError>(this IEnumerable<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        foreach (var result in results)
        {
            if (!result.IsSuccess)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether every result in an array succeeded. An empty array returns <c>true</c>.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <returns><c>true</c> when no result failed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool AllSucceeded<TSuccess, TError>(this Result<TSuccess, TError>[] results)
    {
        ArgumentNullException.ThrowIfNull(results);

        for (var index = 0; index < results.Length; index++)
        {
            if (!results[index].IsSuccess)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether every result in a read-only list succeeded. An empty list returns <c>true</c>.
    /// </summary>
    /// <typeparam name="TSuccess">The type of each success value.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <returns><c>true</c> when no result failed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool AllSucceeded<TSuccess, TError>(this IReadOnlyList<Result<TSuccess, TError>> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        for (var index = 0; index < results.Count; index++)
        {
            if (!results[index].IsSuccess)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Attempts to find the first failure in source order, stopping as soon as one is found.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <param name="error">The first typed error, which may be <c>null</c>, or the default value when no failure exists.</param>
    /// <returns><c>true</c> if a failure exists, even if its typed error is <c>null</c>; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool TryFirstFailure<TSuccess, TError>(this IEnumerable<Result<TSuccess, TError>> results, out TError? error)
    {
        ArgumentNullException.ThrowIfNull(results);

        foreach (var result in results)
        {
            if (result.TryGetError(out error))
            {
                return true;
            }
        }

        error = default;
        return false;
    }

    /// <summary>
    /// Attempts to find the first failure in source order, stopping as soon as one is found.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <param name="error">The first typed error, which may be <c>null</c>, or the default value when no failure exists.</param>
    /// <returns><c>true</c> if a failure exists, even if its typed error is <c>null</c>; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool TryFirstFailure<TSuccess, TError>(this Result<TSuccess, TError>[] results, out TError? error)
    {
        ArgumentNullException.ThrowIfNull(results);

        for (var index = 0; index < results.Length; index++)
        {
            if (results[index].TryGetError(out error))
            {
                return true;
            }
        }

        error = default;
        return false;
    }

    /// <summary>
    /// Attempts to find the first failure in source order, stopping as soon as one is found.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success values.</typeparam>
    /// <typeparam name="TError">The type of the error values.</typeparam>
    /// <param name="results">The results to inspect.</param>
    /// <param name="error">The first typed error, which may be <c>null</c>, or the default value when no failure exists.</param>
    /// <returns><c>true</c> if a failure exists, even if its typed error is <c>null</c>; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <c>null</c>.</exception>
    public static bool TryFirstFailure<TSuccess, TError>(this IReadOnlyList<Result<TSuccess, TError>> results, out TError? error)
    {
        ArgumentNullException.ThrowIfNull(results);

        for (var index = 0; index < results.Count; index++)
        {
            if (results[index].TryGetError(out error))
            {
                return true;
            }
        }

        error = default;
        return false;
    }

    private static int InitialCapacity<T>(IEnumerable<T> source)
        => source is ICollection<T> collection && collection.Count > 0 ? collection.Count : 4;

    private static T[] Grow<T>(T[] buffer, int count, bool clearOnReturn)
    {
        var grown = ArrayPool<T>.Shared.Rent(buffer.Length * 2);
        Array.Copy(buffer, grown, count);
        ArrayPool<T>.Shared.Return(buffer, clearOnReturn);
        return grown;
    }
}
