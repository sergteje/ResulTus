// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Collections;

namespace ResulTus.Benchmarks;

// Proof-only Q05 workload; this fixture is not part of the ordinary inventory.
[MemoryDiagnoser]
[ShortRunJob]
public class FailFastTraversalQ05
{
    private const int Count = 1024;

    [Params(1, 4, 16)]
    public int Degree { get; set; }

    [Params(false, true)]
    public bool Asynchronous { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        const long expected = (long)Count * (Count - 1) / 2;
        if (await CollectSuccess() != expected || await FailFastSuccess() != expected ||
            await FailFastMiddleFailure() != Count / 2)
            throw new InvalidOperationException("Q05 workload correctness failed.");
    }

    private static async IAsyncEnumerable<int> Stream()
    {
        await Task.CompletedTask;
        for (var i = 0; i < Count; i++)
            yield return i;
    }

    private async Task<Result<int, int>> Select(int row, CancellationToken token)
    {
        if (Asynchronous)
            await Task.Yield();
        token.ThrowIfCancellationRequested();
        return Result<int, int>.Success(row);
    }

    private async Task<Result<int, int>> SelectMiddleFailure(int row, CancellationToken token)
    {
        if (Asynchronous)
            await Task.Yield();
        token.ThrowIfCancellationRequested();
        return row == Count / 2 ? Result<int, int>.Failure(row) : Result<int, int>.Success(row);
    }

    [Benchmark(Baseline = true)]
    public async Task<long> CollectSuccess()
    {
        var report = await Stream().TraverseParallelAsync(Select, Degree);
        long checksum = 0;
        foreach (var result in report.Results)
            checksum += result.TryGetValue(out var value) ? value : -1;
        return checksum;
    }

    [Benchmark]
    public async Task<long> FailFastSuccess()
    {
        var result = await Stream().TraverseParallelFailFastAsync(Select, Degree);
        return result.TryGetValue(out var values) ? values!.Sum(static value => (long)value) : -1;
    }

    [Benchmark]
    public async Task<int> FailFastMiddleFailure()
    {
        var result = await Stream().TraverseParallelFailFastAsync(SelectMiddleFailure, Degree);
        return result.TryGetError(out var error) ? error : -1;
    }
}
