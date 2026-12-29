// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Workflow;

namespace ResulTus.Benchmarks;

[MemoryDiagnoser]
public class WorkflowCompositionBenchmark
{
    private static readonly Error StepFailure = Error.Failure("STEP_FAILED");
    private Workflow<State> _inline = null!;
    private Workflow<State> _composed = null!;
    private State _initial;
    private Action<WorkflowObservation> _observer = null!;
    private int _observations;

    // Zero = success; fail at first or last of the three steps.
    [Params(0, 1, 3)]
    public int FailureStep { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        _initial = new State(0, FailureStep);
        var reusable = WorkflowBuilder<State>.Create().Then(Advance).Then(Advance).Build();
        _composed = WorkflowBuilder<State>.Create().ThenWorkflow(reusable).Then(Advance).Build();
        _inline = WorkflowBuilder<State>.Create().Then(Advance).Then(Advance).Then(Advance).Build();
        _observer = _ => _observations++;
        Validate(await Inline());
        Validate(await Composed());
        Validate(await Observed());
        var expectedObservations = FailureStep == 1 ? 4 : 8;
        if (_observations != expectedObservations)
            throw new InvalidOperationException("Workflow observation count mismatch.");
    }

    private static Result<State> Advance(State state)
        => state.Value + 1 == state.FailureStep
            ? Result<State>.Failure(StepFailure)
            : Result<State>.Success(state with { Value = state.Value + 1 });

    private void Validate(Result<State, WorkflowError> result)
    {
        if (FailureStep == 0)
        {
            if (!result.TryGetValue(out var actual) || actual != new State(3, 0))
                throw new InvalidOperationException("Workflow success fixture mismatch.");
        }
        else if (!result.TryGetError(out var error) || error is null || error.Error != StepFailure || error.HasCompensationErrors)
        {
            throw new InvalidOperationException("Workflow failure fixture mismatch.");
        }
    }

    [Benchmark(Baseline = true)]
    public ValueTask<Result<State, WorkflowError>> Inline() => _inline.ExecuteAsync(_initial);

    [Benchmark]
    public ValueTask<Result<State, WorkflowError>> Composed() => _composed.ExecuteAsync(_initial);

    [Benchmark]
    public ValueTask<Result<State, WorkflowError>> Observed()
    {
        _observations = 0;
        return _composed.ExecuteObservedAsync(_initial, _observer);
    }

    [GlobalCleanup]
    public void Cleanup() => GC.KeepAlive(_observations);

    public readonly record struct State(int Value, int FailureStep);
}
