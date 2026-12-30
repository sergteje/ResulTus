// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using ResulTus.Resilience.Tests;

namespace ResulTus.Workflow.Tests;

/// <summary>Explicit parallel fan-out preserves branch isolation, bounds and deterministic unwind.</summary>
public sealed class WorkflowParallelTests
{
    /// <summary>Invalid configuration is rejected before invoking branch definitions; snapshots do not change.</summary>
    [Fact]
    public async Task Parallel_ShouldValidateAndSnapshotDefinitions()
    {
        var builder = WorkflowBuilder<int>.Create();
        var configured = 0;
        Action<WorkflowBranchBuilder<int>> branch = body =>
        {
            configured++;
            body.Then(x => Result<int>.Success(x + 1));
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Parallel(0, Input, Merge, branch));
        Assert.Throws<ArgumentNullException>(() => builder.Parallel(1, null!, Merge, branch));
        Assert.Throws<ArgumentNullException>(() => builder.Parallel(1, Input, null!, branch));
        Assert.Throws<ArgumentNullException>(() => builder.Parallel(1, Input, Merge, null!));
        Assert.Throws<ArgumentException>(() => builder.Parallel(1, Input, Merge));
        Assert.Throws<ArgumentException>(() => builder.Parallel(1, Input, Merge, branch, null!));
        Assert.Equal(0, configured);

        var definitions = new[] { branch };
        var first = builder.Parallel(1, Input, Merge, definitions).Build();
        definitions[0] = _ => throw new InvalidOperationException("definition must be snapshotted");
        builder.Then(_ => Result<int>.Failure(Error.Failure("LATER")));
        var result = await first.ExecuteAsync(5, TestContext.Current.CancellationToken);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(6, value);
        Assert.Equal(1, configured);
    }

    /// <summary>Only two branches overlap; out-of-order completion still yields one ordered merge.</summary>
    [Fact]
    public async Task Parallel_ShouldBoundActiveBranchesAndMergeInRegistrationOrder()
    {
        var gates = new[] { Gate(), Gate(), Gate() };
        var admittedThird = Gate();
        var active = 0;
        var merges = 0;
        var starts = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, (_, index) => index, (outer, values) =>
            {
                merges++;
                Assert.Equal(7, outer);
                Assert.Equal(new[] { 10, 11, 12 }, values);
                Assert.Equal(0, Volatile.Read(ref active));
                return Result<int>.Success(values.Sum());
            }, [.. Enumerable.Range(0, 3).Select(index => (Action<WorkflowBranchBuilder<int>>)(body =>
                body.Then(async (state, token) =>
                {
                    starts.Add(index);
                    Assert.Equal(index, state);
                    Assert.InRange(Interlocked.Increment(ref active), 1, 2);
                    if (index == 2)
                        admittedThird.SetResult(true);
                    await gates[index].Task.WaitAsync(token);
                    Interlocked.Decrement(ref active);
                    return Result<int>.Success(state + 10);
                })))])
            .Build();

        var running = workflow.ExecuteAsync(7, TestContext.Current.CancellationToken).AsTask();
        Assert.Equal(new[] { 0, 1 }, starts);
        Assert.False(running.IsCompleted);
        gates[1].SetResult(true);
        await admittedThird.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 0, 1, 2 }, starts);
        gates[2].SetResult(true);
        gates[0].SetResult(true);
        var result = await running;
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(33, value);
        Assert.Equal(1, merges);
    }

    /// <summary>A synchronous failure stops admission, drains noncooperative started work and unwinds its successful steps.</summary>
    [Fact]
    public async Task Parallel_ShouldDrainStopAndUnwindOnlyCompletedSteps()
    {
        var release = Gate();
        var touched = new List<string>();
        var mergeCalls = 0;
        var events = new List<WorkflowObservation>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(x => Result<int>.Success(x + 1), x => Record(touched, $"outer:{x}"))
            .Parallel(2, Input, (x, values) =>
            {
                mergeCalls++;
                return Merge(x, values);
            },
                first => first.ThenCompensated(async (x, _) =>
                {
                    await release.Task;
                    return Result<int>.Success(x + 2);
                }, (x, _) => Task.FromResult(Record(touched, $"first:{x}"))),
                second => second.ThenCompensated(x => Result<int>.Success(x + 3),
                    x => Record(touched, $"second:{x}"))
                    .Then(_ => Result<int>.Failure(Error.Failure("BRANCH")))
                    .Then(_ => throw new InvalidOperationException("unreachable step")),
                third => third.Then(_ => throw new InvalidOperationException("unadmitted branch")))
            .Then(_ => throw new InvalidOperationException("unreachable outer step"))
            .Build();

        var running = workflow.ExecuteObservedAsync(10, events.Add, TestContext.Current.CancellationToken).AsTask();
        Assert.False(running.IsCompleted);
        Assert.Empty(touched);
        release.SetResult(true);
        var result = await running;
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("BRANCH", error!.Error.Code);
        Assert.Empty(error.SecondaryErrors);
        Assert.Equal(0, mergeCalls);
        Assert.Equal(new[] { "second:24", "first:13", "outer:11" }, touched);
        Assert.Equal(new[] { "1/parallel/1/0", "1/parallel/0/0", "0" },
            events.Where(x => x.Operation == WorkflowObservationOperation.Compensation
                && x.Kind == WorkflowObservationKind.Started).Select(x => x.Path));
        Assert.DoesNotContain(events, x => x.Path.Contains("/parallel/2/", StringComparison.Ordinal));
    }

    /// <summary>Earlier registration wins even when it fails last, preserving secondary failures and ordered compensation failures.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveDeterministicPrimarySecondaryAndCompensationErrors()
    {
        var release = Gate();
        var recovered = false;
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                first => first.ThenCompensated(x => Result<int>.Success(x + 1),
                    _ => Result.Failure(Error.Failure("UNDO_A")))
                    .Then(async (_, _) =>
                    {
                        await release.Task;
                        return Result<int>.Failure(Error.Failure("FIRST"));
                    }),
                second => second.ThenCompensated(x => Result<int>.Success(x + 1),
                    _ => Result.Failure(Error.Failure("UNDO_B")))
                    .Then(_ => Result<int>.Failure(Error.Failure("SECOND"))))
            .Recover((x, _) =>
            {
                recovered = true;
                return Result<int>.Success(x);
            })
            .Build();
        var running = workflow.ExecuteAsync(10, TestContext.Current.CancellationToken).AsTask();
        Assert.False(running.IsCompleted);
        release.SetResult(true);
        var result = await running;
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("FIRST", error!.Error.Code);
        Assert.Equal(new[] { "SECOND" }, error.SecondaryErrors.Select(x => x.Code));
        Assert.Equal(new[] { "UNDO_B", "UNDO_A" }, error.CompensationErrors.Select(x => x.Code));
        Assert.False(recovered);
        Assert.Throws<NotSupportedException>(() => ((IList<Error>)error.SecondaryErrors).Clear());
    }

    /// <summary>A failed outer merge uses pre-fan-out state; later outer failures use merged state but keep branch-local compensation states.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Parallel_ShouldKeepBranchStatesAfterMerge(bool mergeFails)
    {
        var undo = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(x => Result<int>.Success(x + 1), x => Record(undo, $"outer:{x}"))
            .Parallel(2, Input, (_, values) => mergeFails
                ? Result<int>.Failure(Error.Failure("MERGE"))
                : Result<int>.Success(values.Sum()),
                child => child.ThenCompensated(x => Result<int>.Success(x + 1), x => Record(undo, $"A:{x}"))
                    .Then(x => Result<int>.Success(x + 1)),
                child => child.ThenCompensated(x => Result<int>.Success(x + 3), x => Record(undo, $"B:{x}")))
            .ThenCompensated(x => Result<int>.Success(x + 2), x => Record(undo, $"later:{x}"))
            .Then(_ => Result<int>.Failure(Error.Failure("LATER")))
            .Build();
        var result = await workflow.ExecuteAsync(5, TestContext.Current.CancellationToken);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(mergeFails ? "MERGE" : "LATER", error!.Error.Code);
        Assert.Equal(mergeFails ? new[] { "B:19", "A:8", "outer:6" }
            : new[] { "later:29", "B:19", "A:8", "outer:29" }, undo);
    }

    /// <summary>Nested branch journals retain their own bound states even after an outer merge and failure.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveNestedJournals()
    {
        var undo = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                child => child.Parallel(1, Input, Merge,
                    nested => nested.ThenCompensated(x => Result<int>.Success(x + 2), x =>
                    {
                        undo.Add(x);
                        return Result.Success();
                    }))
                    .ThenCompensated(x => Result<int>.Success(x + 5), x =>
                    {
                        undo.Add(x);
                        return Result.Success();
                    }),
                child => child.ThenCompensated(x => Result<int>.Success(x + 1), x =>
                {
                    undo.Add(x);
                    return Result.Success();
                }))
            .Then(_ => Result<int>.Failure(Error.Failure("AFTER")))
            .Build();
        var result = await workflow.ExecuteAsync(10, TestContext.Current.CancellationToken);
        Assert.True(result.IsFailure);
        Assert.Equal(new[] { 21, 17, 12 }, undo);
    }

    /// <summary>Nested returned failures flatten by structural registration order, including distinct equal error values.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveNestedSecondaryFailuresAndRecoveryContract()
    {
        var releaseOuter = Gate();
        var releaseInner = Gate();
        var recovered = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                child => child.Parallel(2, Input, Merge,
                    first => first.Then(async (_, _) =>
                    {
                        await releaseInner.Task;
                        return Result<int>.Failure(Error.Failure("A"));
                    }),
                    second => second.Then(_ => Result<int>.Failure(Error.Failure("B")))),
                child => child.Then(async (_, _) =>
                {
                    await releaseOuter.Task;
                    return Result<int>.Failure(Error.Failure("B"));
                }))
            .Recover((x, primary) =>
            {
                recovered++;
                Assert.Equal(10, x);
                Assert.Equal("A", primary.Code);
                return Result<int>.Failure(Error.Failure("RECOVERY"));
            })
            .Build();

        var running = workflow.ExecuteAsync(10, TestContext.Current.CancellationToken).AsTask();
        releaseOuter.SetResult(true);
        releaseInner.SetResult(true);
        var result = await running;
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("RECOVERY", error!.Error.Code);
        Assert.Equal(new[] { "B", "B" }, error.SecondaryErrors.Select(x => x.Code));
        Assert.Equal(1, recovered);
    }

    /// <summary>Real exceptions dominate returned failure; started work drains and opt-in alone compensates.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Parallel_ShouldRethrowOriginalExceptionAndPreserveOptIn(bool exceptional)
    {
        var release = Gate();
        var fault = new InvalidOperationException("primary");
        var undo = new List<int>();
        var reports = new List<Error?>();
        var builder = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                first => first.ThenCompensated(async (x, _) =>
                {
                    await release.Task;
                    return Result<int>.Success(x + 1);
                }, (x, _) =>
                {
                    undo.Add(x);
                    return Task.FromResult(Result.Failure(Error.Failure("UNDO")));
                }).Then(_ => Result<int>.Failure(Error.Failure("RESULT"))),
                second => second.Then(_ => throw fault),
                never => never.Then(_ => throw new InvalidOperationException("unadmitted")))
            .Recover((_, _) => throw new InvalidOperationException("recovery must not run"));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1), (error, value, _) =>
            {
                Assert.Same(fault, error);
                reports.Add(value);
            });

        var running = builder.Build().ExecuteAsync(10, TestContext.Current.CancellationToken).AsTask();
        Assert.False(running.IsCompleted);
        Assert.Empty(undo);
        release.SetResult(true);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => await running);
        Assert.Same(fault, thrown);
        Assert.Equal(exceptional ? new[] { 11 } : Array.Empty<int>(), undo);
        Assert.Equal(exceptional ? new[] { "UNDO" } : Array.Empty<string>(), reports.Select(x => x!.Value.Code));
    }

    /// <summary>Two thrown branch exceptions select the lowest registered one, even when it faults last.</summary>
    [Fact]
    public async Task Parallel_ShouldRethrowLowestRegisteredBranchException()
    {
        var release = Gate();
        var primary = new InvalidOperationException("first registered");
        var secondary = new ArgumentException("second registered");
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                first => first.Then(async (_, _) =>
                {
                    await release.Task;
                    throw primary;
                }),
                second => second.Then(_ => throw secondary))
            .Build();

        var running = workflow.ExecuteAsync(10, TestContext.Current.CancellationToken).AsTask();
        Assert.False(running.IsCompleted);
        release.SetResult(true);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => await running);
        Assert.Same(primary, thrown);
    }

    /// <summary>Branch-local cancellation is a genuine exception and preserves its own token when the caller is not canceled.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveBranchLocalCancellation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var original = new OperationCanceledException(source.Token);
        var caller = TestContext.Current.CancellationToken;
        var events = new List<WorkflowObservation>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                child => child.Then(_ => throw original),
                never => never.Then(_ => throw new InvalidOperationException("unadmitted")))
            .Build();

        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await workflow.ExecuteObservedAsync(10, events.Add, caller));
        Assert.Same(original, thrown);
        Assert.Equal(source.Token, thrown.CancellationToken);
        Assert.False(caller.IsCancellationRequested);
        Assert.Contains(events, value => value.Path == "0/parallel/0/0"
            && value.Kind == WorkflowObservationKind.Cancelled);
        Assert.DoesNotContain(events, value => value.Path.Contains("/parallel/1/", StringComparison.Ordinal));
    }

    /// <summary>A synchronous merge callback throwing during caller cancellation retains the existing callback propagation policy.</summary>
    [Fact]
    public async Task Parallel_ShouldPreserveThrownMergeWhileCallerCancels()
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var original = new InvalidOperationException("merge callback");
        var undo = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, (_, _) =>
            {
                caller.Cancel();
                throw original;
            }, branch => branch.ThenCompensated(x => Result<int>.Success(x + 1), x =>
            {
                undo.Add(x);
                return Result.Success();
            }))
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await workflow.ExecuteAsync(10, caller.Token));
        Assert.Same(original, thrown);
        Assert.True(caller.IsCancellationRequested);
        Assert.Equal(new[] { 11 }, undo);
    }

    /// <summary>External cancellation wins a concurrent exception and drains noncooperative work before exceptional cleanup.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Parallel_ShouldGiveCallerCancellationPrecedence(bool exceptional)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var release = Gate();
        var undo = new List<int>();
        var builder = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                first => first.ThenCompensated(async (x, _) =>
                {
                    await release.Task;
                    return Result<int>.Success(x + 1);
                }, (x, token) =>
                {
                    Assert.NotEqual(caller.Token, token);
                    Assert.False(token.IsCancellationRequested);
                    undo.Add(x);
                    return Task.FromResult(Result.Success());
                }),
                second => second.Then(_ =>
                {
                    caller.Cancel();
                    throw new InvalidOperationException("secondary");
                }));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1));

        var running = builder.Build().ExecuteAsync(10, caller.Token).AsTask();
        Assert.False(running.IsCompleted);
        Assert.Empty(undo);
        release.SetResult(true);
        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await running);
        Assert.Equal(caller.Token, canceled.CancellationToken);
        Assert.Equal(exceptional ? new[] { 11 } : Array.Empty<int>(), undo);
    }

    /// <summary>The established cooperative exceptional cleanup timeout skips remaining journals and reports timeout.</summary>
    [Fact]
    public async Task Parallel_ShouldRespectExistingExceptionalDeadline()
    {
        var clock = new TestTimeProvider();
        var deadline = TimeSpan.FromSeconds(5);
        var original = new InvalidOperationException("primary");
        var undone = new List<int>();
        var reports = new List<Exception?>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                first => first.ThenCompensated(x => Result<int>.Success(x + 1), x =>
                {
                    undone.Add(x);
                    return Result.Success();
                }),
                second => second.ThenCompensated((x, _) => Task.FromResult(Result<int>.Success(x + 1)),
                    (x, token) =>
                    {
                        undone.Add(x);
                        clock.Advance(deadline);
                        Assert.True(token.IsCancellationRequested);
                        return Task.FromResult(Result.Success());
                    }))
            .Then(_ => throw original)
            .CompensateOnExceptionalTermination(deadline, (_, _, error) => reports.Add(error), clock)
            .Build();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await workflow.ExecuteAsync(10, TestContext.Current.CancellationToken));
        Assert.Same(original, thrown);
        Assert.Equal(new[] { 21 }, undone);
        Assert.IsType<TimeoutException>(Assert.Single(reports));
    }

    /// <summary>Concurrent executions of one plan own separate copied states and preserve stable observation paths.</summary>
    [Fact]
    public async Task Parallel_ShouldSupportConcurrentPlanReuseAndIsolatedStates()
    {
        var release = Gate();
        var plan = WorkflowBuilder<List<int>>.Create()
            .Parallel(2, (state, index) => new List<int>(state) { index },
                (state, children) => Result<List<int>>.Success([.. state, .. children.Select(x => x.Sum())]),
                left => left.Then(async (state, token) =>
                {
                    await release.Task.WaitAsync(token);
                    state.Add(10);
                    return Result<List<int>>.Success(state);
                }),
                right => right.Then(async (state, token) =>
                {
                    await release.Task.WaitAsync(token);
                    state.Add(20);
                    return Result<List<int>>.Success(state);
                }))
            .Build();
        var leftInput = new List<int> { 1 };
        var rightInput = new List<int> { 2 };
        var leftEvents = new List<WorkflowObservation>();
        var rightEvents = new List<WorkflowObservation>();
        var leftRun = plan.ExecuteObservedAsync(leftInput, leftEvents.Add, TestContext.Current.CancellationToken).AsTask();
        var rightRun = plan.ExecuteObservedAsync(rightInput, rightEvents.Add, TestContext.Current.CancellationToken).AsTask();
        release.SetResult(true);
        var results = await Task.WhenAll(leftRun, rightRun);
        Assert.True(results[0].TryGetValue(out var left));
        Assert.True(results[1].TryGetValue(out var right));
        Assert.Equal(new[] { 1, 11, 22 }, left);
        Assert.Equal(new[] { 2, 12, 23 }, right);
        Assert.Equal(new[] { 1 }, leftInput);
        Assert.Equal(new[] { 2 }, rightInput);
        foreach (var events in new[] { leftEvents, rightEvents })
        {
            Assert.Equal(8, events.Count);
            Assert.Equal("workflow", events[0].Path);
            Assert.Equal(WorkflowObservationOperation.Parallel, events[1].Operation);
            Assert.Equal(WorkflowObservationKind.Succeeded, events[^1].Kind);
            Assert.Equal(new[] { "0/parallel/0/0", "0/parallel/1/0" },
                events.Where(x => x.Operation == WorkflowObservationOperation.Step
                    && x.Kind == WorkflowObservationKind.Started).Select(x => x.Path));
        }
    }

    /// <summary>Exceptions originating from state creation or the merge preserve exact identity and policy.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Parallel_ShouldPreserveFactoryOrMergeException(bool factoryFails)
    {
        var fault = new InvalidOperationException("factory or merge");
        var undone = new List<int>();
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, (x, index) => factoryFails && index == 1 ? throw fault : Input(x, index),
                (_, _) => throw fault,
                first => first.ThenCompensated(x => Result<int>.Success(x + 1), x =>
                {
                    undone.Add(x);
                    return Result.Success();
                }),
                second => second.ThenCompensated(x => Result<int>.Success(x + 1), x =>
                {
                    undone.Add(x);
                    return Result.Success();
                }))
            .CompensateOnExceptionalTermination(TimeSpan.FromMinutes(1))
            .Build();
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await workflow.ExecuteAsync(10, TestContext.Current.CancellationToken));
        Assert.Same(fault, thrown);
        Assert.Equal(factoryFails ? new[] { 11 } : new[] { 21, 11 }, undone);
    }

    /// <summary>Parallel Activity metadata remains bounded, state-free and preserves the existing ambient activity.</summary>
    [Fact]
    public async Task Parallel_ShouldRecordOnlyStructuralActivityData()
    {
        using var activity = new Activity("workflow parallel test").Start();
        activity.IsAllDataRequested = true;
        var workflow = WorkflowBuilder<int>.Create()
            .Parallel(2, Input, Merge,
                child => child.Then(x => Result<int>.Success(x + 1)),
                child => child.Then(x => Result<int>.Success(x + 2)))
            .Build();
        var result = await workflow.ExecuteWithActivityAsync(42, TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Same(activity, Activity.Current);
        var events = activity.Events.ToArray();
        Assert.Equal(8, events.Length);
        Assert.All(events, entry =>
        {
            Assert.Equal("resultus.workflow.operation", entry.Name);
            Assert.Equal(new[]
            {
                "resultus.workflow.operation", "resultus.workflow.kind", "resultus.workflow.path"
            }, entry.Tags.Select(tag => tag.Key));
            Assert.DoesNotContain(entry.Tags, tag => Equals(tag.Value, 42));
        });
        Assert.Contains(events, entry => entry.Tags.Any(tag =>
            tag.Key == "resultus.workflow.path" && Equals(tag.Value, "0/parallel/1/0")));
    }

    private static TaskCompletionSource<bool> Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static int Input(int state, int index) => state + index * 10;

    private static Result<int> Merge(int _, IReadOnlyList<int> states) => Result<int>.Success(states.Sum());

    private static Result Record(List<string> values, string value)
    {
        values.Add(value);
        return Result.Success();
    }
}
