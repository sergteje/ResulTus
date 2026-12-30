// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Resilience;

namespace ResulTus.Benchmarks;

[MemoryDiagnoser]
public class ResilienceDeadlineBenchmark
{
    private static readonly Func<CancellationToken, ValueTask<Result<int>>> _operation =
        static _ => ValueTask.FromResult(Result<int>.Success(42));

    private readonly ResiliencePolicy _baseline = new ResiliencePolicyBuilder().Build();
    private readonly ResiliencePolicy _deadline = new ResiliencePolicyBuilder().Deadline(TimeSpan.FromMinutes(1)).Build();

    [GlobalSetup]
    public async Task Validate()
    {
        if (!(await WithoutDeadline()).TryGetValue(out var baseline) || baseline != 42
            || !(await WithDeadline()).TryGetValue(out var bounded) || bounded != 42)
        {
            throw new InvalidOperationException("Deadline benchmark fixtures must return the same value.");
        }
    }

    [Benchmark(Baseline = true)]
    public ValueTask<Result<int>> WithoutDeadline() => _baseline.ExecuteValueTaskAsync(_operation);

    [Benchmark]
    public ValueTask<Result<int>> WithDeadline() => _deadline.ExecuteValueTaskAsync(_operation);
}
