// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Tests;

/// <summary>Exercises flat async result capture with explicit exception classification.</summary>
public sealed class TryResultAsyncTests
{
    private static readonly Error Original = Error.Forbidden("DENIED");
    private static readonly Error Classified = Error.Unexpected("CLASSIFIED");

    /// <summary>Returned results are not wrapped or classified across either async shape.</summary>
    [Fact]
    public async Task GivenReturnedResults_WhenCaptured_ThenExactResultsRemain()
    {
        using var source = new CancellationTokenSource();
        var calls = 0;
        Error Map(Exception exception) { calls++; return Classified; }
        var value = Result<string?>.Success(null);
        var unit = Result.Failure(Original);
        (await Result.TryResultAsync(token =>
        {
            token.Should().Be(source.Token);
            return Task.FromResult(value);
        }, Map, source.Token)).Should().Be(value);
        (await Result.TryResultValueTaskAsync(_ => ValueTask.FromResult(Result<int>.Failure(Original)), Map, TestContext.Current.CancellationToken))
            .Should().Be(Result<int>.Failure(Original));
        (await Result.TryResultAsync(_ => Task.FromResult(unit), Map, TestContext.Current.CancellationToken)).Should().Be(unit);
        (await Result.TryResultValueTaskAsync(_ => ValueTask.FromResult(Result.Success()), Map, TestContext.Current.CancellationToken)).Should().Be(Result.Success());
        calls.Should().Be(0);
    }

    /// <summary>Unexpected errors are classified once, with the original exception instance.</summary>
    [Fact]
    public async Task GivenThrownException_WhenCaptured_ThenMapperReturnsExactFailure()
    {
        var exception = new InvalidOperationException("failure");
        var calls = 0;
        Error Map(Exception actual) { actual.Should().BeSameAs(exception); calls++; return Classified; }
        (await Result.TryResultAsync<int>(_ => Task.FromException<Result<int>>(exception), Map, TestContext.Current.CancellationToken)).Should().Be(Result<int>.Failure(Classified));
        (await Result.TryResultValueTaskAsync<int>(_ => throw exception, Map, TestContext.Current.CancellationToken)).Should().Be(Result<int>.Failure(Classified));
        (await Result.TryResultAsync(_ => Task.FromException<Result>(exception), Map, TestContext.Current.CancellationToken)).Should().Be(Result.Failure(Classified));
        (await Result.TryResultValueTaskAsync(_ => throw exception, Map, TestContext.Current.CancellationToken)).Should().Be(Result.Failure(Classified));
        calls.Should().Be(4);
    }

    /// <summary>Cancellation never enters the classifier, whether before or during the operation.</summary>
    [Fact]
    public async Task GivenCancellation_WhenCaptured_ThenOperationCancelledPropagates()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var calls = 0;
        Error Map(Exception _) { calls++; return Classified; }
        Func<Task>[] actions =
        [
            () => Result.TryResultAsync<int>(_ => throw new InvalidOperationException("unreachable"), Map, source.Token),
            () => Result.TryResultValueTaskAsync<int>(_ => throw new OperationCanceledException(source.Token), Map).AsTask(),
            () => Result.TryResultAsync(_ => throw new InvalidOperationException("unreachable"), Map, source.Token),
            () => Result.TryResultValueTaskAsync(_ => throw new OperationCanceledException(source.Token), Map).AsTask(),
        ];
        foreach (var action in actions)
        {
            (await action.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        }
        calls.Should().Be(0);
    }

    /// <summary>Cancellation requested during running work does not replace a returned result.</summary>
    [Fact]
    public async Task GivenCancellationAfterInvocation_WhenActionReturns_ThenResultIsPreserved()
    {
        using var taskSource = new CancellationTokenSource();
        using var valueTaskSource = new CancellationTokenSource();
        var calls = 0;
        Error Map(Exception _) { calls++; return Classified; }

        var taskResult = await Result.TryResultAsync<int>(async token =>
        {
            token.Should().Be(taskSource.Token);
            await Task.Yield();
            taskSource.Cancel();
            return Result<int>.Failure(Original);
        }, Map, taskSource.Token);
        taskResult.Should().Be(Result<int>.Failure(Original));

        var valueTaskResult = await Result.TryResultValueTaskAsync(async token =>
        {
            token.Should().Be(valueTaskSource.Token);
            await Task.Yield();
            valueTaskSource.Cancel();
            return Result.Success();
        }, Map, valueTaskSource.Token);
        valueTaskResult.Should().Be(Result.Success());
        calls.Should().Be(0);
    }

    /// <summary>Cancellation from an asynchronously faulting operation retains control-flow semantics.</summary>
    [Fact]
    public async Task GivenAsynchronousCancellation_WhenCaptured_ThenMapperIsSkipped()
    {
        using var source = new CancellationTokenSource();
        var calls = 0;
        Error Map(Exception _) { calls++; return Classified; }
        Func<Task> action = () => Result.TryResultAsync(async token =>
        {
            await Task.Yield();
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return Result.Success();
        }, Map, source.Token);
        (await action.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(source.Token);
        calls.Should().Be(0);
    }

    /// <summary>Invalid callbacks are rejected and classifier exceptions are not classified again.</summary>
    [Fact]
    public async Task GivenInvalidCallbacks_WhenCaptured_ThenGuardAndMapperExceptionsPropagate()
    {
        Func<Task>[] invalid =
        [
            () => Result.TryResultAsync<int>(null!, _ => Classified),
            () => Result.TryResultValueTaskAsync<int>(_ => ValueTask.FromResult(Result<int>.Success(1)), null!).AsTask(),
            () => Result.TryResultAsync(_ => Task.FromResult(Result.Success()), null!),
            () => Result.TryResultValueTaskAsync(null!, _ => Classified).AsTask(),
        ];
        foreach (var call in invalid)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }

        var mapperError = new InvalidOperationException("map");
        Func<Task> mapper = () => Result.TryResultAsync<int>(_ => throw new Exception("source"), _ => throw mapperError);
        (await mapper.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(mapperError);
    }
}
