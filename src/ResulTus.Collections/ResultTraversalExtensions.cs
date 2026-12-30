// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Collections;

/// <summary>Opt-in collecting and bounded parallel fail-fast traversal.</summary>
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

    /// <summary>
    /// Collects every typed outcome with a bounded window of concurrent asynchronous projections.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <typeparam name="TError">The error value type.</typeparam>
    /// <param name="source">The async source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of in-flight projections.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>A materialized report in source order, regardless of completion order.</returns>
    /// <remarks>
    /// Functional failures are collected without stopping admission. Exceptions and cancellation stop
    /// admission, signal cooperative work, and drain every started projection before disposing the source.
    /// Work that ignores cancellation is still awaited. No partial report or rollback is provided.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="selector"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    public static Task<TraversalReport<TSuccess, TError>> TraverseParallelAsync<TSource, TSuccess, TError>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess, TError>>> selector,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
        => TraverseParallelCoreAsync<TSource, Result<TSuccess, TError>, TSuccess, TError>(
            source, selector, static result => result, maxDegreeOfParallelism, cancellationToken);

    /// <summary>
    /// Collects every value-tier outcome with a bounded window of concurrent asynchronous projections.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <param name="source">The async source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of in-flight projections.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>A materialized report in source order, regardless of completion order.</returns>
    /// <remarks>
    /// Functional failures are collected without stopping admission. Exceptions and cancellation stop
    /// admission, signal cooperative work, and drain every started projection before disposing the source.
    /// Work that ignores cancellation is still awaited. No partial report or rollback is provided.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="selector"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    public static Task<TraversalReport<TSuccess, Error>> TraverseParallelAsync<TSource, TSuccess>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess>>> selector,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
        => TraverseParallelCoreAsync<TSource, Result<TSuccess>, TSuccess, Error>(
            source, selector, ToTyped, maxDegreeOfParallelism, cancellationToken);

    /// <summary>Traverses typed results in parallel and stops admission on the first observed functional failure.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <typeparam name="TError">The error value type.</typeparam>
    /// <param name="source">The asynchronous source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of in-flight projections.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>Read-only successes in input order, or the lowest-index functional failure among admitted outcomes.</returns>
    /// <remarks>Stop is cooperative: already admitted work is awaited and a pending source read may finish
    /// without admitting its element. Caller cancellation takes precedence, then genuine faults including
    /// unrelated cancellation. Only cancellation carrying the signaled linked token is internal stop.
    /// No partial success report or rollback is provided.</remarks>
    public static Task<Result<IReadOnlyList<TSuccess>, TError>> TraverseParallelFailFastAsync<TSource, TSuccess, TError>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess, TError>>> selector,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
        => TraverseParallelFailFastCoreAsync<TSource, Result<TSuccess, TError>, TSuccess, TError>(
            source, selector, static result => result, maxDegreeOfParallelism, cancellationToken);

    /// <summary>Traverses value-tier results in parallel and stops admission on the first observed functional failure.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <param name="source">The asynchronous source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of in-flight projections.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>Read-only successes in input order, or the lowest-index functional failure among admitted outcomes.</returns>
    /// <remarks>Stop is cooperative: already admitted work is awaited and a pending source read may finish
    /// without admitting its element. Caller cancellation takes precedence, then genuine faults including
    /// unrelated cancellation. Only cancellation carrying the signaled linked token is internal stop.
    /// No partial success report or rollback is provided.</remarks>
    public static async Task<Result<IReadOnlyList<TSuccess>>> TraverseParallelFailFastAsync<TSource, TSuccess>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess>>> selector,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
    {
        var result = await TraverseParallelFailFastCoreAsync<TSource, Result<TSuccess>, TSuccess, Error>(
            source, selector, ToTyped, maxDegreeOfParallelism, cancellationToken).ConfigureAwait(false);
        return result.Match(Result<IReadOnlyList<TSuccess>>.Success, Result<IReadOnlyList<TSuccess>>.Failure);
    }

    /// <summary>Reads the source once and yields independent, read-only batches of at most the specified size.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <param name="source">The asynchronous source.</param>
    /// <param name="batchSize">The positive maximum size of each batch.</param>
    /// <param name="cancellationToken">The caller token, combined with enumeration cancellation.</param>
    /// <returns>A lazy sequence of nonempty batches, including the final incomplete batch.</returns>
    /// <remarks>No next batch is read until the consumer advances. Validation occurs at enumeration.
    /// Payload objects retain their original reference semantics.</remarks>
    public static async IAsyncEnumerable<IReadOnlyList<TSource>> BatchAsync<TSource>(
        this IAsyncEnumerable<TSource> source, int batchSize,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        cancellationToken.ThrowIfCancellationRequested();

        var batch = new List<TSource>(Math.Min(batchSize, 16));
        await foreach (var element in source.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            batch.Add(element);
            if (batch.Count == batchSize)
            {
                yield return batch.AsReadOnly();
                cancellationToken.ThrowIfCancellationRequested();
                batch = new List<TSource>(Math.Min(batchSize, 16));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (batch.Count != 0)
        {
            yield return batch.AsReadOnly();
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Processes independent typed results in bounded batches, yielding each report before reading the next batch.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <typeparam name="TError">The error value type.</typeparam>
    /// <param name="source">The asynchronous source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="batchSize">The positive maximum number of source and report elements per batch.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of concurrent projections; defaults to one.</param>
    /// <param name="cancellationToken">The caller token, combined with enumeration cancellation.</param>
    /// <returns>Read-only reports with the zero-based global offset of their first element.</returns>
    /// <remarks>Each batch is fully read, then processed in source order. The global index of an outcome
    /// is Offset + its report index. The consumer controls retention of previous reports. Functional
    /// failures are collected; exceptions or cancellation propagate and no incomplete report is yielded.
    /// Already yielded reports and completed side effects are not rolled back.</remarks>
    public static IAsyncEnumerable<(long Offset, TraversalReport<TSuccess, TError> Report)> TraverseBatchesAsync<TSource, TSuccess, TError>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess, TError>>> selector,
        int batchSize, int maxDegreeOfParallelism = 1, CancellationToken cancellationToken = default)
        => TraverseBatchesCoreAsync<TSource, Result<TSuccess, TError>, TSuccess, TError>(
            source, selector, static result => result, batchSize, maxDegreeOfParallelism, cancellationToken);

    /// <summary>Processes independent value-tier outcomes in bounded batches, yielding each report before reading the next batch.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TSuccess">The success value type.</typeparam>
    /// <param name="source">The asynchronous source, enumerated once.</param>
    /// <param name="selector">The fallible asynchronous projection.</param>
    /// <param name="batchSize">The positive maximum number of source and report elements per batch.</param>
    /// <param name="maxDegreeOfParallelism">The positive maximum number of concurrent projections; defaults to one.</param>
    /// <param name="cancellationToken">The caller token, combined with enumeration cancellation.</param>
    /// <returns>Read-only reports with the zero-based global offset of their first element.</returns>
    /// <remarks>Each batch is fully read, then processed in source order. The global index of an outcome
    /// is Offset + its report index. The consumer controls retention of previous reports. Functional
    /// failures are collected; exceptions or cancellation propagate and no incomplete report is yielded.
    /// Already yielded reports and completed side effects are not rolled back.</remarks>
    public static IAsyncEnumerable<(long Offset, TraversalReport<TSuccess, Error> Report)> TraverseBatchesAsync<TSource, TSuccess>(
        this IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<Result<TSuccess>>> selector,
        int batchSize, int maxDegreeOfParallelism = 1, CancellationToken cancellationToken = default)
        => TraverseBatchesCoreAsync<TSource, Result<TSuccess>, TSuccess, Error>(
            source, selector, ToTyped, batchSize, maxDegreeOfParallelism, cancellationToken);

    private static async IAsyncEnumerable<(long Offset, TraversalReport<TSuccess, TError> Report)> TraverseBatchesCoreAsync<TSource, TResult, TSuccess, TError>(
        IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<TResult>> selector,
        Func<TResult, Result<TSuccess, TError>> convert,
        int batchSize, int maxDegreeOfParallelism,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDegreeOfParallelism);
        cancellationToken.ThrowIfCancellationRequested();

        long offset = 0;
        await foreach (var batch in source.BatchAsync(batchSize, cancellationToken).ConfigureAwait(false))
        {
            var elements = EnumerateBatchAsync(batch, cancellationToken);
            var report = maxDegreeOfParallelism == 1
                ? await TraverseAllCoreAsync<TSource, TResult, TSuccess, TError>(
                    elements, selector, convert, cancellationToken).ConfigureAwait(false)
                : await TraverseParallelCoreAsync<TSource, TResult, TSuccess, TError>(
                    elements, selector, convert, maxDegreeOfParallelism, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            yield return (offset, report);
            cancellationToken.ThrowIfCancellationRequested();
            offset = checked(offset + report.ProcessedCount);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static async IAsyncEnumerable<TSource> EnumerateBatchAsync<TSource>(
        IReadOnlyList<TSource> batch, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        foreach (var element in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return element;
        }
    }

    private static async Task<TraversalReport<TSuccess, TError>> TraverseParallelCoreAsync<TSource, TResult, TSuccess, TError>(
        IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<TResult>> selector,
        Func<TResult, Result<TSuccess, TError>> convert,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDegreeOfParallelism);
        cancellationToken.ThrowIfCancellationRequested();

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var results = new List<Result<TSuccess, TError>>();
        var pending = new List<Task<(int Index, TResult Value)>>(Math.Min(maxDegreeOfParallelism, 16));
        var succeeded = 0;
        ExceptionDispatchInfo? firstFailure = null;

        try
        {
            var enumerator = source.GetAsyncEnumerator(stop.Token);
            await using (enumerator.ConfigureAwait(false))
            {
                try
                {
                    while (true)
                    {
                        stop.Token.ThrowIfCancellationRequested();

                        // Make room before reading another element. There is no separate unbounded
                        // producer queue, and completed work is harvested regardless of source index.
                        if (pending.Count == maxDegreeOfParallelism)
                        {
                            await CollectOneAsync().ConfigureAwait(false);
                        }

                        stop.Token.ThrowIfCancellationRequested();
                        var hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                        stop.Token.ThrowIfCancellationRequested();
                        if (!hasNext)
                        {
                            break;
                        }

                        var element = enumerator.Current;
                        var index = results.Count;
                        results.Add(default);
                        var task = InvokeAsync(element, index);
                        pending.Add(task);
                        if (task.IsCompleted)
                        {
                            await CollectOneAsync().ConfigureAwait(false);
                        }
                    }

                    while (pending.Count != 0)
                    {
                        await CollectOneAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception exception)
                {
                    SignalFailure(exception);
                    try
                    {
                        // WhenAll waits for every initiated projection and observes all its faults.
                        // Preserve the first failure, not a secondary cancellation caused by it.
                        await Task.WhenAll(pending).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                        // All remaining tasks have settled; the primary failure is rethrown below.
                    }

                    throw;
                }
            }

            stop.Token.ThrowIfCancellationRequested();
            return new TraversalReport<TSuccess, TError>(results, succeeded);
        }
        catch (Exception)
        {
            // Caller cancellation wins, including cancellation during source disposal.
            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Read(ref firstFailure)?.Throw();
            throw;
        }

        async Task<(int Index, TResult Value)> InvokeAsync(TSource element, int index)
        {
            try
            {
                stop.Token.ThrowIfCancellationRequested();
                return (index, await selector(element, stop.Token).ConfigureAwait(false));
            }
            catch (Exception exception)
            {
                SignalFailure(exception);
                throw;
            }
        }

        async Task CollectOneAsync()
        {
            stop.Token.ThrowIfCancellationRequested();
            var readyIndex = pending.FindIndex(static task => task.IsCompleted);
            var completed = readyIndex >= 0
                ? pending[readyIndex]
                : await Task.WhenAny(pending).ConfigureAwait(false);

            // Await first so a thrown task remains part of the drained set.
            var (index, selected) = await completed.ConfigureAwait(false);
            pending.Remove(completed);
            stop.Token.ThrowIfCancellationRequested();

            var result = convert(selected);
            results[index] = result;
            if (result.IsSuccess)
            {
                succeeded++;
            }
        }

        void SignalFailure(Exception exception)
        {
            if (stop.IsCancellationRequested)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref firstFailure, ExceptionDispatchInfo.Capture(exception), null) is null)
            {
                try
                {
                    stop.Cancel();
                }
                catch (AggregateException)
                {
                    // A cancellation callback must not replace the original operation failure.
                }
            }
        }
    }

    private static async Task<Result<IReadOnlyList<TSuccess>, TError>> TraverseParallelFailFastCoreAsync<TSource, TResult, TSuccess, TError>(
        IAsyncEnumerable<TSource> source,
        Func<TSource, CancellationToken, Task<TResult>> selector,
        Func<TResult, Result<TSuccess, TError>> convert,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDegreeOfParallelism);
        cancellationToken.ThrowIfCancellationRequested();

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var gate = new object();
        var values = new List<TSuccess>();
        var pending = new List<Task<(int Index, TSuccess Value)>>(Math.Min(maxDegreeOfParallelism, 16));
        var stopped = false;
        var failureIndex = int.MaxValue;
        TError failure = default!;
        ExceptionDispatchInfo? fault = null;
        IAsyncEnumerator<TSource>? enumerator = null;

        try
        {
            enumerator = source.GetAsyncEnumerator(stop.Token);
            while (CanAdmit())
            {
                if (pending.Count == maxDegreeOfParallelism)
                {
                    await CollectOneAsync().ConfigureAwait(false);
                }

                // Reserve no separate producer queue; even a pending source read uses this window.
                if (!CanAdmit() || !await enumerator.MoveNextAsync().ConfigureAwait(false))
                {
                    break;
                }

                var element = enumerator.Current;
                // This gate is the admission boundary. No user callback executes under the lock.
                if (!CanAdmit())
                {
                    break;
                }

                var index = values.Count;
                values.Add(default!);
                var task = InvokeAsync(element, index);
                pending.Add(task);
                if (task.IsCompleted)
                {
                    await CollectOneAsync().ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception)
        {
            RecordException(exception);
        }

        // Every admitted worker observes its own result/fault, including after stop.
        while (pending.Count != 0)
        {
            await CollectOneAsync().ConfigureAwait(false);
        }

        if (enumerator is not null)
        {
            try
            {
                await enumerator.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                RecordException(exception);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        fault?.Throw();
        return failureIndex != int.MaxValue
            ? Result<IReadOnlyList<TSuccess>, TError>.Failure(failure)
            : Result<IReadOnlyList<TSuccess>, TError>.Success(values.AsReadOnly());

        bool CanAdmit()
        {
            lock (gate)
            {
                return !stopped && !stop.IsCancellationRequested;
            }
        }

        async Task<(int Index, TSuccess Value)> InvokeAsync(TSource element, int index)
        {
            try
            {
                stop.Token.ThrowIfCancellationRequested();
                var result = convert(await selector(element, stop.Token).ConfigureAwait(false));
                if (result.TryGetValue(out var value))
                {
                    return (index, value!);
                }

                result.TryGetError(out var error);
                bool signal;
                lock (gate)
                {
                    if (index < failureIndex)
                    {
                        failureIndex = index;
                        failure = error!;
                    }

                    signal = !stopped;
                    stopped = true;
                }

                if (signal)
                {
                    SignalStop();
                }
            }
            catch (Exception exception)
            {
                RecordException(exception);
            }

            return (index, default!);
        }

        async Task CollectOneAsync()
        {
            var readyIndex = pending.FindIndex(static task => task.IsCompleted);
            var completed = readyIndex >= 0
                ? pending[readyIndex]
                : await Task.WhenAny(pending).ConfigureAwait(false);
            var (index, value) = await completed.ConfigureAwait(false);
            pending.Remove(completed);
            values[index] = value;
        }

        void RecordException(Exception exception)
        {
            if (exception is OperationCanceledException canceled &&
                canceled.CancellationToken == stop.Token && stop.IsCancellationRequested)
            {
                return;
            }

            bool signal;
            lock (gate)
            {
                fault ??= ExceptionDispatchInfo.Capture(exception);
                signal = !stopped;
                stopped = true;
            }

            if (signal)
            {
                SignalStop();
            }
        }

        void SignalStop()
        {
            try
            {
                stop.Cancel();
            }
            catch (AggregateException exception)
            {
                // User cancellation callbacks are real faults, not functional failures.
                lock (gate)
                {
                    fault ??= ExceptionDispatchInfo.Capture(exception);
                }
            }
        }
    }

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
