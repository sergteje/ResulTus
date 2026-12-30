// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Workflow;

namespace ResulTus.Benchmarks;

// Proof-only Q05 workload; ordinary benchmark inventory remains unchanged.
[MemoryDiagnoser]
[ShortRunJob]
public class WorkflowIterationQ05
{
    private Workflow<int> _flattened = null!;
    private Workflow<int> _loop = null!;
    private Action<WorkflowObservation> _observer = null!;
    private long _observations;

    [Params(1, 4, 16)]
    public int Iterations { get; set; }

    [Params(false, true)]
    public bool Observed { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var flattened = WorkflowBuilder<int>.Create();
        for (var index = 0; index < Iterations; index++)
            flattened.Then(static state => Result<int>.Success(state + 1));
        _flattened = flattened.Build();

        var iterations = Iterations;
        _loop = WorkflowBuilder<int>.Create()
            .RepeatWhile(state => state < iterations, iterations,
                static body => body.Then(static state => Result<int>.Success(state + 1)))
            .Build();
        _observer = observation =>
            _observations += observation.Path.Length + (int)observation.Operation + (int)observation.Kind;
        if (await Flattened() != Iterations || await BoundedLoop() != Iterations)
            throw new InvalidOperationException("Equivalent final state was not preserved.");
    }

    [Benchmark(Baseline = true)]
    public async Task<int> Flattened()
        => Read(Observed ? await _flattened.ExecuteObservedAsync(0, _observer) : await _flattened.ExecuteAsync(0));

    [Benchmark]
    public async Task<int> BoundedLoop()
        => Read(Observed ? await _loop.ExecuteObservedAsync(0, _observer) : await _loop.ExecuteAsync(0));

    private static int Read(Result<int, WorkflowError> result)
        => result.TryGetValue(out var value) ? value : -1;

    [GlobalCleanup]
    public void Cleanup() => GC.KeepAlive(_observations);
}
