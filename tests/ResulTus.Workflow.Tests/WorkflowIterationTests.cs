// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Workflow.Tests;

/// <summary>Bounded sequential iteration preserves state, compensation and observation semantics.</summary>
public sealed class WorkflowIterationTests
{
    /// <summary>Zero, one, multiple and exhausted bounds recheck the predicate before admitting work.</summary>
    [Theory]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(0, 0, 1, 0, true)]
    [InlineData(0, 1, 1, 1, false)]
    [InlineData(0, 1, 2, 1, true)]
    [InlineData(0, 5, 3, 3, false)]
    [InlineData(0, 3, 4, 3, true)]
    [InlineData(5, 3, 3, 0, false)]
    public async Task RepeatWhile_ShouldRecheckPredicateAndRespectBound(
        int initial, int maximum, int target, int expectedIterations, bool exhausted)
    {
        var conditions = 0;
        var bodyCalls = 0;
        var bodyConfigurations = 0;
        var after = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .RepeatWhile(state =>
            {
                conditions++;
                return state < target;
            }, maximum, body =>
            {
                bodyConfigurations++;
                body.Then(state =>
                {
                    bodyCalls++;
                    return Result<int>.Success(state + 1);
                });
            })
            .Then(state =>
            {
                after++;
                return Result<int>.Success(state);
            })
            .Build();

        var result = await workflow.ExecuteAsync(initial, TestContext.Current.CancellationToken);
        if (exhausted)
        {
            Assert.True(result.TryGetError(out var error));
            Assert.Equal("Workflow.IterationLimitExceeded", error!.Error.Code);
            Assert.Empty(error.CompensationErrors);
        }
        else
        {
            Assert.True(result.TryGetValue(out var value));
            Assert.Equal(initial + expectedIterations, value);
        }

        Assert.Equal(expectedIterations + 1, conditions);
        Assert.Equal(expectedIterations, bodyCalls);
        Assert.Equal(1, bodyConfigurations);
        Assert.Equal(exhausted ? 0 : 1, after);
    }

    /// <summary>Invalid configuration is rejected before the body is configured.</summary>
    [Fact]
    public void RepeatWhile_ShouldRejectInvalidConfiguration()
    {
        var configurations = 0;
        var builder = WorkflowBuilder<int>.Create();
        Assert.Throws<ArgumentNullException>(() => builder.RepeatWhile(null!, 1, _ => configurations++));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.RepeatWhile(_ => true, -1, _ => configurations++));
        Assert.Throws<ArgumentNullException>(() => builder.RepeatWhile(_ => true, 1, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.When(_ => true,
            branch => branch.RepeatWhile(_ => true, -1, _ => configurations++)));
        Assert.Equal(0, configurations);
    }

    /// <summary>A mid-body failure unwinds all completed steps in reverse structural iteration order and recovers once.</summary>
    [Fact]
    public async Task FailedIteration_ShouldUnwindExactlyOnceAndRecover()
    {
        var undo = new List<string>();
        var events = new List<string>();
        var workflow = WorkflowBuilder<int>.Create()
            .ThenCompensated(state => Result<int>.Success(state + 1), state =>
            {
                undo.Add($"outer@{state}");
                return Result.Success();
            })
            .RepeatWhile(_ => true, 4, body => body
                .ThenCompensated(state => Result<int>.Success(state + 1), state =>
                {
                    undo.Add($"A@{state}");
                    return Result.Success();
                })
                .ThenCompensated(state => state == 6
                    ? Result<int>.Failure(Error.Failure("BODY"))
                    : Result<int>.Success(state + 1), state =>
                {
                    undo.Add($"B@{state}");
                    return Result.Success();
                }))
            .Then(_ => throw new InvalidOperationException("unreachable"))
            .Recover((state, error) =>
            {
                undo.Add($"recover@{state}:{error.Code}");
                return Result<int>.Success(state);
            })
            .Build();

        var result = await workflow.ExecuteObservedAsync(0, observation => events.Add(Format(observation)),
            TestContext.Current.CancellationToken);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(6, value);
        Assert.Equal(new[] { "A@6", "B@6", "A@6", "B@6", "A@6", "outer@6", "recover@6:BODY" }, undo);
        Assert.Equal(new[]
        {
            "workflow:Workflow:Started", "0:Step:Started", "0:Step:Succeeded",
            "1:Loop:Started",
            "1/iteration/0/0:Step:Started", "1/iteration/0/0:Step:Succeeded",
            "1/iteration/0/1:Step:Started", "1/iteration/0/1:Step:Succeeded",
            "1/iteration/1/0:Step:Started", "1/iteration/1/0:Step:Succeeded",
            "1/iteration/1/1:Step:Started", "1/iteration/1/1:Step:Succeeded",
            "1/iteration/2/0:Step:Started", "1/iteration/2/0:Step:Succeeded",
            "1/iteration/2/1:Step:Started", "1/iteration/2/1:Step:Failed", "1:Loop:Failed",
            "1/iteration/2/0:Compensation:Started", "1/iteration/2/0:Compensation:Succeeded",
            "1/iteration/1/1:Compensation:Started", "1/iteration/1/1:Compensation:Succeeded",
            "1/iteration/1/0:Compensation:Started", "1/iteration/1/0:Compensation:Succeeded",
            "1/iteration/0/1:Compensation:Started", "1/iteration/0/1:Compensation:Succeeded",
            "1/iteration/0/0:Compensation:Started", "1/iteration/0/0:Compensation:Succeeded",
            "0:Compensation:Started", "0:Compensation:Succeeded",
            "recovery:Recovery:Started", "recovery:Recovery:Succeeded", "workflow:Workflow:Succeeded"
        }, events);
    }

    /// <summary>Exhaustion is a functional failure; compensation errors suppress recovery and preserve their order.</summary>
    [Fact]
    public async Task Exhaustion_ShouldReturnLimitAndCompensationErrors()
    {
        var calls = new List<string>();
        var recovered = false;
        var workflow = WorkflowBuilder<int>.Create()
            .RepeatWhile(_ => true, 2, body => body
                .ThenCompensated(state => Result<int>.Success(state + 1), state =>
                {
                    calls.Add($"A@{state}");
                    return Result.Failure(Error.Failure("UNDO_A"));
                })
                .ThenCompensated(state => Result<int>.Success(state + 1), state =>
                {
                    calls.Add($"B@{state}");
                    return Result.Failure(Error.Failure("UNDO_B"));
                }))
            .Recover((state, _) =>
            {
                recovered = true;
                return Result<int>.Success(state);
            })
            .Build();

        var result = await workflow.ExecuteAsync(0, TestContext.Current.CancellationToken);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("Workflow.IterationLimitExceeded", error!.Error.Code);
        Assert.Equal(new[] { "B@4", "A@4", "B@4", "A@4" }, calls);
        Assert.Equal(new[] { "UNDO_B", "UNDO_A", "UNDO_B", "UNDO_A" }, error.CompensationErrors.Select(e => e.Code));
        Assert.False(recovered);
    }

    /// <summary>Pre-cancellation and cancellation by the predicate are observed before any body starts.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_ShouldPreventBodyAdmission(bool beforeExecution)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var conditions = 0;
        var starts = 0;
        var workflow = WorkflowBuilder<int>.Create()
            .RepeatWhile(_ =>
            {
                conditions++;
                source.Cancel();
                return false;
            }, 1, body => body.Then(state =>
            {
                starts++;
                return Result<int>.Success(state);
            }))
            .Build();
        if (beforeExecution)
            source.Cancel();

        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await workflow.ExecuteAsync(0, source.Token));
        Assert.Equal(source.Token, canceled.CancellationToken);
        Assert.Equal(beforeExecution ? 0 : 1, conditions);
        Assert.Equal(0, starts);
    }

    /// <summary>Late cancellation after a successful asynchronous step preserves the completed step for opt-in exceptional cleanup.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateCancellation_ShouldObserveSuccessAndRespectExceptionalPolicy(bool exceptional)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var undo = new List<int>();
        var events = new List<string>();
        var conditions = 0;
        var builder = WorkflowBuilder<int>.Create()
            .RepeatWhile(_ =>
            {
                conditions++;
                return true;
            }, 2, body => body.ThenCompensated(async (state, _) =>
            {
                await Task.Yield();
                source.Cancel();
                return Result<int>.Success(state + 1);
            }, (state, _) =>
            {
                undo.Add(state);
                return Task.FromResult(Result.Success());
            }));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1));

        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await builder.Build().ExecuteObservedAsync(0, observation => events.Add(Format(observation)), source.Token));
        Assert.Equal(source.Token, canceled.CancellationToken);
        Assert.Equal(1, conditions);
        Assert.Equal(exceptional ? new[] { 1 } : Array.Empty<int>(), undo);
        var expected = new List<string>
        {
            "workflow:Workflow:Started", "0:Loop:Started",
            "0/iteration/0/0:Step:Started", "0/iteration/0/0:Step:Succeeded", "0:Loop:Cancelled"
        };
        if (exceptional)
        {
            expected.Add("0/iteration/0/0:Compensation:Started");
            expected.Add("0/iteration/0/0:Compensation:Succeeded");
        }
        expected.Add("workflow:Workflow:Cancelled");
        Assert.Equal(expected, events);
    }

    /// <summary>A faulty predicate after a successful iteration rethrows its original exception under either cleanup policy.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PredicateFault_ShouldPreserveOriginalExceptionAndPolicy(bool exceptional)
    {
        var original = new InvalidOperationException("predicate fault");
        var undo = new List<int>();
        var builder = WorkflowBuilder<int>.Create()
            .RepeatWhile(state => state == 0 ? true : throw original, 3,
                body => body.ThenCompensated(state => Result<int>.Success(state + 1), state =>
                {
                    undo.Add(state);
                    return Result.Success();
                }));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1));

        var observed = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await builder.Build().ExecuteAsync(0, TestContext.Current.CancellationToken));
        Assert.Same(original, observed);
        Assert.Equal(exceptional ? new[] { 1 } : Array.Empty<int>(), undo);
    }

    /// <summary>A genuine asynchronous body exception only unwinds completed nodes under exceptional opt-in.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BodyFault_ShouldRespectExceptionalPolicy(bool exceptional)
    {
        var original = new InvalidOperationException("body fault");
        var undo = new List<int>();
        var events = new List<string>();
        var builder = WorkflowBuilder<int>.Create()
            .RepeatWhile(_ => true, 3, body => body
                .ThenCompensated(state => Result<int>.Success(state + 1), state =>
                {
                    undo.Add(state);
                    return Result.Success();
                })
                .Then((_, _) => Task.FromException<Result<int>>(original)));
        if (exceptional)
            builder.CompensateOnExceptionalTermination(TimeSpan.FromSeconds(1));

        var observed = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await builder.Build().ExecuteObservedAsync(0, observation => events.Add(Format(observation)),
                TestContext.Current.CancellationToken));
        Assert.Same(original, observed);
        Assert.Equal(exceptional ? new[] { 1 } : Array.Empty<int>(), undo);
        Assert.Contains("0/iteration/0/1:Step:Faulted", events);
        Assert.Contains("0:Loop:Faulted", events);
        Assert.DoesNotContain("0/iteration/1/0:Step:Started", events);
        Assert.Equal("workflow:Workflow:Faulted", events[^1]);
    }

    /// <summary>A nested immutable loop can execute concurrently with independent input and observer state.</summary>
    [Fact]
    public async Task NestedRepeatWhile_ShouldReuseImmutablePlanAcrossExecutions()
    {
        var token = TestContext.Current.CancellationToken;
        var entered = 0;
        var configurations = 0;
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        WorkflowBranchBuilder<int>? captured = null;
        var workflow = WorkflowBuilder<int>.Create()
            .When(_ => true, branch => branch.RepeatWhile(state => state % 10 < 2, 3, body =>
            {
                configurations++;
                captured = body;
                body.Then(async (state, ct) =>
                {
                    if (state % 10 == 0)
                    {
                        if (Interlocked.Increment(ref entered) == 2)
                            bothStarted.SetResult();
                        await release.Task.WaitAsync(ct);
                    }
                    return Result<int>.Success(state + 1);
                });
            }))
            .Build();
        captured!.Then(_ => throw new InvalidOperationException("must not mutate built loop"));

        var firstEvents = new List<string>();
        var secondEvents = new List<string>();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        var first = workflow.ExecuteObservedAsync(0, observation => firstEvents.Add(Format(observation)), cancel.Token).AsTask();
        var second = workflow.ExecuteObservedAsync(10, observation => secondEvents.Add(Format(observation)), cancel.Token).AsTask();
        try
        {
            await bothStarted.Task.WaitAsync(token);
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
            release.SetResult();

            var outcomes = await Task.WhenAll(first, second);
            Assert.True(outcomes[0].TryGetValue(out var firstState));
            Assert.True(outcomes[1].TryGetValue(out var secondState));
            Assert.Equal(2, firstState);
            Assert.Equal(12, secondState);
            Assert.Equal(1, configurations);
            Assert.Equal(firstEvents, secondEvents);
            Assert.Equal(new[]
            {
                "workflow:Workflow:Started", "0:Branch:Started", "0/true/0:Loop:Started",
                "0/true/0/iteration/0/0:Step:Started", "0/true/0/iteration/0/0:Step:Succeeded",
                "0/true/0/iteration/1/0:Step:Started", "0/true/0/iteration/1/0:Step:Succeeded",
                "0/true/0:Loop:Succeeded", "0:Branch:Succeeded", "workflow:Workflow:Succeeded"
            }, firstEvents);
        }
        finally
        {
            cancel.Cancel();
            release.TrySetResult();
            try { await Task.WhenAll(first, second); }
            catch (OperationCanceledException) { }
        }
    }

    private static string Format(WorkflowObservation observation)
        => $"{observation.Path}:{observation.Operation}:{observation.Kind}";
}
