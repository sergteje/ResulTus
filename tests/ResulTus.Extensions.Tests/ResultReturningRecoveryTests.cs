// Copyright (c) ResulTus. All rights reserved.

using System.Threading.Tasks.Sources;

namespace ResulTus.Extensions.Tests;

/// <summary>Exercises result-returning asynchronous recovery for the single-error value tier.</summary>
public sealed class ResultReturningRecoveryTests
{
    private static readonly Error Missing = Error.NotFound("EXPORT_NOT_FOUND", "global export missing");
    private static readonly Error Forbidden = Error.Forbidden("DENIED", "not authorized");
    private static readonly Error AlternateFailure = Error.Timeout("SCOPED_TIMEOUT", "scoped lookup timed out");

    /// <summary>A successful source, including a null success, never invokes recovery.</summary>
    [Fact]
    public async Task GivenSuccess_WhenRecovering_ThenOriginalResultIsReturned()
    {
        var original = Result<string?>.Success(null);
        var calls = 0;
        ValueTask<Result<string?>> Recover(Error error, CancellationToken token)
        {
            calls++;
            return ValueTask.FromResult(Result<string?>.Failure(error));
        }

        (await Task.FromResult(original).RecoverResultAsync(Recover)).Should().Be(original);
        (await ValueTask.FromResult(original).RecoverResultAsync(Recover)).Should().Be(original);
        calls.Should().Be(0);
    }

    /// <summary>Alternate operations preserve their own successful or failed result without flattening loss.</summary>
    /// <param name="failure">Whether the alternate operation fails.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenEligibleFailure_WhenRecovering_ThenAlternateResultIsReturnedExactly(bool failure)
    {
        var original = Result<int>.Failure(Missing);
        var expected = failure ? Result<int>.Failure(AlternateFailure) : Result<int>.Success(42);
        using var source = new CancellationTokenSource();
        var calls = 0;
        async ValueTask<Result<int>> Recover(Error error, CancellationToken token)
        {
            error.Should().Be(Missing);
            token.Should().Be(source.Token);
            calls++;
            await Task.Yield();
            return expected;
        }

        (await Task.FromResult(original).RecoverResultAsync(Recover, source.Token)).Should().Be(expected);
        (await ValueTask.FromResult(original).RecoverResultAsync(Recover, source.Token)).Should().Be(expected);
        calls.Should().Be(2);
    }

    /// <summary>Caller-selected recovery does not invoke the alternate operation for ineligible errors.</summary>
    [Fact]
    public async Task GivenIneligibleFailure_WhenFallbackIsSelective_ThenOriginalErrorIsReturned()
    {
        var calls = 0;
        ValueTask<Result<int>> ScopedLookup(CancellationToken token)
        {
            calls++;
            return ValueTask.FromResult(Result<int>.Failure(AlternateFailure));
        }

        ValueTask<Result<int>> Recover(Error error, CancellationToken token)
            => error.Code == Missing.Code ? ScopedLookup(token) : ValueTask.FromResult(Result<int>.Failure(error));

        var ineligible = Result<int>.Failure(Forbidden);
        (await Task.FromResult(ineligible).RecoverResultAsync(Recover)).Should().Be(ineligible);
        (await ValueTask.FromResult(ineligible).RecoverResultAsync(Recover)).Should().Be(ineligible);
        calls.Should().Be(0);

        (await Task.FromResult(Result<int>.Failure(Missing)).RecoverResultAsync(Recover))
            .Should().Be(Result<int>.Failure(AlternateFailure));
        calls.Should().Be(1);
    }

    /// <summary>Pre-cancellation takes precedence over either source branch and never calls recovery.</summary>
    [Fact]
    public async Task GivenPreCancelledToken_WhenRecovering_ThenCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var calls = 0;
        ValueTask<Result<int>> Recover(Error error, CancellationToken token)
        {
            calls++;
            return ValueTask.FromResult(Result<int>.Failure(error));
        }

        var task = () => Task.FromResult(Result<int>.Failure(Missing)).RecoverResultAsync(Recover, source.Token).AsTask();
        var valueTask = () => ValueTask.FromResult(Result<int>.Success(42)).RecoverResultAsync(Recover, source.Token).AsTask();
        (await task.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        (await valueTask.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(0);
    }

    /// <summary>A token cancelled while the source is pending is passed to the recovery, whose exception is not wrapped.</summary>
    [Fact]
    public async Task GivenPendingSource_WhenCancelledDuringAwait_ThenRecoveryObservesTheSameToken()
    {
        using var source = new CancellationTokenSource();
        var pendingSource = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var pending = pendingSource.Task.RecoverResultAsync((error, token) =>
        {
            calls++;
            token.Should().Be(source.Token);
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Result<int>.Failure(error));
        }, source.Token).AsTask();

        source.Cancel();
        pendingSource.SetResult(Result<int>.Failure(Missing));
        var run = () => pending;
        (await run.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(1);
    }

    /// <summary>Source and recovery ValueTasks backed by one-shot sources are consumed only once.</summary>
    [Fact]
    public async Task GivenOneShotValueTasks_WhenRecovering_ThenEachIsAwaitedOnce()
    {
        var original = new SingleUseSource<Result<int>>(Result<int>.Failure(Missing));
        var alternate = new SingleUseSource<Result<int>>(Result<int>.Failure(AlternateFailure));
        var result = await original.Task.RecoverResultAsync((_, _) => alternate.Task);
        result.Should().Be(Result<int>.Failure(AlternateFailure));
        original.ConsumptionCount.Should().Be(1);
        alternate.ConsumptionCount.Should().Be(1);
    }

    /// <summary>Null arguments and unexpected source/recovery exceptions retain existing propagation behavior.</summary>
    [Fact]
    public async Task GivenInvalidArgumentsOrExceptions_WhenRecovering_ThenExceptionsAreNotConvertedToResults()
    {
        Task<Result<int>>? nullSource = null;
        Action missingSource = () => nullSource!.RecoverResultAsync((error, _) => ValueTask.FromResult(Result<int>.Failure(error)));
        missingSource.Should().Throw<ArgumentNullException>();
        var missingCallback = () => ValueTask.FromResult(Result<int>.Success(1)).RecoverResultAsync(null!).AsTask();
        await missingCallback.Should().ThrowAsync<ArgumentNullException>();
        var sourceFailure = new InvalidOperationException("source");
        var recoveryFailure = new InvalidOperationException("recovery");
        var sourceThrows = () => Task.FromException<Result<int>>(sourceFailure)
            .RecoverResultAsync((error, _) => ValueTask.FromResult(Result<int>.Failure(error))).AsTask();
        var recoveryThrows = () => ValueTask.FromResult(Result<int>.Failure(Missing))
            .RecoverResultAsync((_, _) => throw recoveryFailure).AsTask();
        (await sourceThrows.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(sourceFailure);
        (await recoveryThrows.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(recoveryFailure);

        // Existing raw-value recovery must still resolve even with a target-typed default lambda.
        (await ValueTask.FromResult(Result<int>.Failure(Missing)).RecoverAsync((_, _) => default))
            .Should().Be(Result<int>.Success(0));
    }

    private sealed class SingleUseSource<T> : IValueTaskSource<T>
    {
        private ManualResetValueTaskSourceCore<T> _core;
        public int ConsumptionCount { get; private set; }

        public SingleUseSource(T value) => _core.SetResult(value);

        public ValueTask<T> Task => new(this, _core.Version);

        public T GetResult(short token)
        {
            if (++ConsumptionCount != 1)
            {
                throw new InvalidOperationException("ValueTask consumed more than once.");
            }

            return _core.GetResult(token);
        }

        public ValueTaskSourceStatus GetStatus(short token) => _core.GetStatus(token);

        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
            => _core.OnCompleted(continuation, state, token, flags);
    }
}
