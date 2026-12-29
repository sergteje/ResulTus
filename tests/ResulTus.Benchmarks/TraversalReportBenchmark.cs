// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Collections;

namespace ResulTus.Benchmarks;

/// <summary>Collect-all processing over a deterministic synthetic asynchronous projection.</summary>
[MemoryDiagnoser]
public class TraversalReportBenchmark
{
    private const int Degree = 4;
    private const int BatchSize = 128;
    private const string InvalidRow = "INVALID_ROW";
    private int[] _source = [];
    private Func<int, CancellationToken, Task<Result<int, string>>> _selector = null!;

    [Params(1024, 16384)]
    public int Count { get; set; }

    // One functional failure at the first and last index, or none; all rows collect every item.
    [Params(false, true)]
    public bool Mixed { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        _source = Enumerable.Range(0, Count).ToArray();
        _selector = ProjectAsync;
        Validate(await Stream().TraverseAllAsync(_selector), 0, Count);
        Validate(await Stream().TraverseParallelAsync(_selector, Degree), 0, Count);
        var offset = 0;
        await foreach (var (batchOffset, report) in Stream().TraverseBatchesAsync(_selector, BatchSize, Degree))
        {
            if (batchOffset != offset)
                throw new InvalidOperationException("Batch offset mismatch.");
            Validate(report, offset, Math.Min(BatchSize, Count - offset));
            offset += report.ProcessedCount;
        }
        if (offset != Count)
            throw new InvalidOperationException("Batched traversal did not consume the full source.");

        var expectedChecksum = await CollectSequential();
        if (await CollectParallel() != expectedChecksum || await CollectBatches() != expectedChecksum)
            throw new InvalidOperationException("Traversal consumer checksum mismatch.");
    }

    private async IAsyncEnumerable<int> Stream()
    {
        await Task.CompletedTask;
        foreach (var item in _source)
            yield return item;
    }

    private bool IsFailure(int value) => Mixed && (value == 0 || value == Count - 1);

    private async Task<Result<int, string>> ProjectAsync(int value, CancellationToken token)
    {
        // Force actual asynchronous completion without network, sleep or clock dependence.
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        return IsFailure(value)
            ? Result<int, string>.Failure(InvalidRow)
            : Result<int, string>.Success(value + 1);
    }

    private void Validate(TraversalReport<int, string> report, int offset, int expectedCount)
    {
        if (report.ProcessedCount != expectedCount)
            throw new InvalidOperationException("Traversal result count mismatch.");
        var failures = 0;
        for (var index = 0; index < expectedCount; index++)
        {
            var sourceIndex = offset + index;
            var (success, value, error) = report.Results[index];
            if (IsFailure(sourceIndex))
            {
                failures++;
                if (success || error != InvalidRow)
                    throw new InvalidOperationException("Traversal error or index mismatch.");
            }
            else if (!success || value != sourceIndex + 1)
                throw new InvalidOperationException("Traversal success or index mismatch.");
        }
        if (report.FailureCount != failures || report.SuccessCount != expectedCount - failures)
            throw new InvalidOperationException("Traversal success/failure counts mismatch.");
    }

    // Consume every row in all variants; the batched consumer does not retain prior reports.
    private static long Consume(TraversalReport<int, string> report)
    {
        long checksum = 0;
        foreach (var result in report.Results)
            checksum += result.TryGetValue(out var value) ? value : -1;
        return checksum;
    }

    [Benchmark(Baseline = true)]
    public async Task<long> CollectSequential()
        => Consume(await Stream().TraverseAllAsync(_selector));

    [Benchmark]
    public async Task<long> CollectParallel()
        => Consume(await Stream().TraverseParallelAsync(_selector, Degree));

    [Benchmark]
    public async Task<long> CollectBatches()
    {
        long checksum = 0;
        await foreach (var (_, report) in Stream().TraverseBatchesAsync(_selector, BatchSize, Degree))
            checksum += Consume(report);
        return checksum;
    }
}
