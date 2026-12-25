// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.TestInfrastructure;

/// <summary>
/// Allocation measurement on a dedicated, residue-free thread.
/// </summary>
/// <remarks>
/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> only sees the measuring thread, but the test
/// host keeps queues on that thread: residue from previous tests (framework work, async
/// continuations, timers) can land its first bytes inside a measured window and masquerade as
/// library allocation — reproducibly under <c>-c Release</c> scheduling. Running the warmup and the
/// window on a fresh thread without flowing the runner's execution context isolates the counter
/// from that residue. The baseline is recorded after warmup; every byte in the measured window
/// is still counted, without averaging or retrying failed readings.
/// </remarks>
internal static class AllocationProbe
{
    /// <summary>
    /// Runs <paramref name="warmups"/> then <paramref name="iterations"/> of
    /// <paramref name="operation"/> on a dedicated thread and returns the bytes allocated inside
    /// the measured window.
    /// </summary>
    /// <param name="operation">The probe. Invoked on the dedicated thread only.</param>
    /// <param name="warmups">Calls discarded before the window opens, priming the JIT paths.</param>
    /// <param name="iterations">Measured calls.</param>
    /// <returns>Bytes allocated on the dedicated thread between the two counter reads.</returns>
    public static long Measure(Func<int> operation, int warmups, int iterations)
    {
        long allocated = 0;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var checksum = 0;
                for (var index = 0; index < warmups; index++)
                {
                    checksum += operation();
                }

                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var index = 0; index < iterations; index++)
                {
                    checksum += operation();
                }

                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                GC.KeepAlive(checksum);
            }
            catch (Exception exception)
            {
                // A failed probe is a failed test, not an unhandled worker-thread crash.
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.UnsafeStart(); // Do not inherit the test runner's ambient ExecutionContext.
        thread.Join();
        failure?.Throw();
        return allocated;
    }

    /// <summary>
    /// Measures a pipeline whose ValueTask must complete synchronously. An incomplete operation
    /// fails the probe rather than awaiting it and possibly reading another thread's counter.
    /// </summary>
    /// <param name="operation">An operation required to return an already-completed ValueTask.</param>
    /// <param name="warmups">Calls discarded before the window opens.</param>
    /// <param name="iterations">Measured calls.</param>
    /// <returns>Bytes allocated on the dedicated thread.</returns>
    public static long MeasureCompleted(Func<ValueTask<int>> operation, int warmups, int iterations)
        => Measure(() =>
        {
            var pending = operation();
            if (!pending.IsCompleted)
                throw new InvalidOperationException("The allocation probe requires synchronous completion.");
            return pending.GetAwaiter().GetResult();
        }, warmups, iterations);
}
