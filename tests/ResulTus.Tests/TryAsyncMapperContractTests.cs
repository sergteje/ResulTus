// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResulTus.Tests;

/// <summary>
/// Tests for the asynchronous capture helpers that take a <c>Func&lt;Exception, Error&gt;</c> mapper:
/// a non-cancellation exception is handed to the mapper so the caller owns the error it produces,
/// while a cancellation is still control flow and is rethrown without the mapper ever running.
/// </summary>
public class TryAsyncMapperContractTests
{
    private static Error MapToConflict(Exception exception)
        => Error.Conflict("USER_CONFLICT", exception.Message);

    /// <summary>
    /// GIVEN a delegate that completes successfully
    /// WHEN <c>TryAsync</c> runs with a mapper
    /// THEN the result MUST be a success carrying the produced value and the mapper MUST NOT run.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithMapper_OnSuccess_ShouldCarryTheValueWithoutMapping()
    {
        var mapperInvocations = 0;

        var result = await Result.TryAsync(
            _ => Task.FromResult(42),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        result.TryGetValue(out var value, out _).Should().BeTrue();
        value.Should().Be(42);
        mapperInvocations.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a delegate that throws a non-cancellation exception
    /// WHEN <c>TryAsync</c> runs with a mapper
    /// THEN the failure MUST carry the error the mapper returned, not <c>Error.FromException</c>, and
    /// the mapper MUST run exactly once.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithMapper_WhenTheDelegateThrows_ShouldCarryTheMappedError()
    {
        var mapperInvocations = 0;

        var result = await Result.TryAsync<int>(
            _ => throw new InvalidOperationException("boom"),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        result.TryGetValue(out _, out var error).Should().BeFalse();
        error.Code.Should().Be("USER_CONFLICT");
        error.Message.Should().Be("boom");
        error.Type.Should().Be(ErrorType.Conflict);
        mapperInvocations.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a delegate that throws a non-cancellation exception
    /// WHEN <c>TryAsync</c> runs with a mapper
    /// THEN the mapper MUST receive the original exception instance, so the caller can read its
    /// concrete type and data instead of a projection of it.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithMapper_ShouldHandTheOriginalExceptionToTheMapper()
    {
        var thrown = new InvalidOperationException("boom");
        Exception? received = null;

        await Result.TryAsync(
            _ => Task.FromException<int>(thrown),
            exception =>
            {
                received = exception;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        received.Should().BeSameAs(thrown);
    }

    /// <summary>
    /// GIVEN a delegate that throws <see cref="OperationCanceledException"/> while the token is not
    /// cancelled
    /// WHEN <c>TryAsync</c> runs with a mapper
    /// THEN the exception MUST be rethrown and the mapper MUST NOT run, because cancellation stays
    /// control flow whether or not the token itself was cancelled.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithMapper_WhenTheDelegateThrowsCancellation_ShouldRethrowWithoutMapping()
    {
        var mapperInvocations = 0;

        var act = () => Result.TryAsync<int>(
            _ => throw new OperationCanceledException(),
            exception =>
            {
                mapperInvocations++;
                return Error.Cancelled("MAPPED_CANCELLATION");
            },
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        mapperInvocations.Should().Be(0);
    }

    /// <summary>
    /// GIVEN an already-cancelled token
    /// WHEN <c>TryAsync</c> runs with a mapper
    /// THEN it MUST throw before the delegate or the mapper runs, so cancelled work never starts.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithMapper_AndCancelledToken_ShouldThrowWithoutRunningAnything()
    {
        var cancellationToken = new CancellationToken(canceled: true);
        var invoked = 0;
        var mapperInvocations = 0;

        var act = () => Result.TryAsync(
            _ =>
            {
                invoked++;
                return Task.FromResult(42);
            },
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            cancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        invoked.Should().Be(0);
        mapperInvocations.Should().Be(0);
    }

    /// <summary>
    /// GIVEN a <c>null</c> mapper
    /// WHEN <c>TryAsync</c> runs
    /// THEN it MUST throw <see cref="ArgumentNullException"/> instead of deferring the failure to
    /// the exception path.
    /// </summary>
    [Fact]
    public async Task TryAsync_WithNullMapper_ShouldThrow()
    {
        var act = () => Result.TryAsync<int>(
            _ => Task.FromResult(42),
            null!,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    /// <summary>
    /// GIVEN a unit <see cref="Task"/> delegate
    /// WHEN the unit <c>TryAsync</c> runs with a mapper on each path
    /// THEN success MUST stay a success and a thrown exception MUST become the mapped failure.
    /// </summary>
    [Fact]
    public async Task TryAsync_Unit_WithMapper_ShouldMapOrSucceed()
    {
        var mapperInvocations = 0;

        var succeeded = await Result.TryAsync(
            _ => Task.CompletedTask,
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);
        var failed = await Result.TryAsync(
            _ => Task.FromException(new InvalidOperationException("boom")),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        succeeded.IsSuccess.Should().BeTrue();
        failed.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("USER_CONFLICT");
        mapperInvocations.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a <see cref="ValueTask{TResult}"/> delegate that throws
    /// WHEN <c>TryValueTaskAsync</c> runs with a mapper
    /// THEN the failure MUST carry the mapped error, and a successful run MUST NOT invoke the mapper.
    /// </summary>
    [Fact]
    public async Task TryValueTaskAsync_WithMapper_ShouldMapTheException()
    {
        var mapperInvocations = 0;

        var succeeded = await Result.TryValueTaskAsync(
            _ => ValueTask.FromResult(42),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);
        var failed = await Result.TryValueTaskAsync<int>(
            _ => throw new InvalidOperationException("boom"),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        succeeded.TryGetValue(out var value, out _).Should().BeTrue();
        value.Should().Be(42);
        failed.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("USER_CONFLICT");
        error.Type.Should().Be(ErrorType.Conflict);
        mapperInvocations.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a unit <see cref="ValueTask"/> delegate
    /// WHEN <c>TryValueTaskAsync</c> runs with a mapper on the failure path and on the cancellation
    /// path
    /// THEN the mapped failure MUST be returned and the cancellation MUST rethrow without mapping.
    /// </summary>
    [Fact]
    public async Task TryValueTaskAsync_Unit_WithMapper_ShouldMapOrRethrowCancellation()
    {
        var mapperInvocations = 0;

        var failed = await Result.TryValueTaskAsync(
            _ => ValueTask.FromException(new InvalidOperationException("boom")),
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken);

        Func<CancellationToken, ValueTask> cancellable = _ => throw new OperationCanceledException();
        var act = () => Result.TryValueTaskAsync(
            cancellable,
            exception =>
            {
                mapperInvocations++;
                return MapToConflict(exception);
            },
            TestContext.Current.CancellationToken).AsTask();

        failed.TryGetError(out var error).Should().BeTrue();
        error.Code.Should().Be("USER_CONFLICT");
        await act.Should().ThrowAsync<OperationCanceledException>();
        mapperInvocations.Should().Be(1);
    }
}
