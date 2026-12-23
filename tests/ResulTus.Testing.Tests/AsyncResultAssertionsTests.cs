// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Testing.Tests;

/// <summary>
/// Tests for the awaited assertion helpers over <c>Task</c> and <c>ValueTask</c> receivers, and for
/// the typed-tier error describer.
/// </summary>
public class AsyncResultAssertionsTests
{
    /// <summary>
    /// GIVEN successful tasks over every tier
    /// WHEN <c>ShouldSucceedAsync</c> awaits them
    /// THEN each MUST return the payload the synchronous helper returns.
    /// </summary>
    [Fact]
    public async Task TaskShouldSucceedAsync_OnSuccess_ShouldReturnThePayload()
    {
        (await Task.FromResult(Result.Success()).ShouldSucceedAsync()).IsSuccess.Should().BeTrue();
        (await Task.FromResult(Result<int>.Success(42)).ShouldSucceedAsync()).Should().Be(42);
        (await Task.FromResult(Result<int, DomainError>.Success(42)).ShouldSucceedAsync()).Should().Be(42);
    }

    /// <summary>
    /// GIVEN failed tasks over every tier
    /// WHEN <c>ShouldSucceedAsync</c> awaits them
    /// THEN each MUST throw with the carried error described in the message.
    /// </summary>
    [Fact]
    public async Task TaskShouldSucceedAsync_OnFailure_ShouldThrowWithTheError()
    {
        var unit = () => Task.FromResult(Result.Failure(Error.NotFound("user.missing", "no such user"))).ShouldSucceedAsync();
        var generic = () => Task.FromResult(Result<int>.Failure(Error.Conflict("duplicate"))).ShouldSucceedAsync();
        var typed = () => Task.FromResult(Result<int, DomainError>.Failure(new DomainError(404, "missing"))).ShouldSucceedAsync();

        (await unit.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("user.missing");
        (await generic.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("duplicate");
        (await typed.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("404")
            .And.Contain("missing");
    }

    /// <summary>
    /// GIVEN failed tasks over every tier
    /// WHEN <c>ShouldFailAsync</c> awaits them
    /// THEN each MUST return the exact error the awaited result carries.
    /// </summary>
    [Fact]
    public async Task TaskShouldFailAsync_OnFailure_ShouldReturnTheError()
    {
        var expected = Error.Timeout("slow");
        var typed = new DomainError(500, "boom");

        (await Task.FromResult(Result.Failure(expected)).ShouldFailAsync()).Should().Be(expected);
        (await Task.FromResult(Result<int>.Failure(expected)).ShouldFailAsync()).Should().Be(expected);
        (await Task.FromResult(Result<int, DomainError>.Failure(typed)).ShouldFailAsync()).Should().Be(typed);
    }

    /// <summary>
    /// GIVEN successful tasks over every tier
    /// WHEN <c>ShouldFailAsync</c> awaits them
    /// THEN each MUST throw instead of returning a success.
    /// </summary>
    [Fact]
    public async Task TaskShouldFailAsync_OnSuccess_ShouldThrow()
    {
        var unit = () => Task.FromResult(Result.Success()).ShouldFailAsync();
        var generic = () => Task.FromResult(Result<int>.Success(1)).ShouldFailAsync();
        var typed = () => Task.FromResult(Result<int, DomainError>.Success(1)).ShouldFailAsync();

        await unit.Should().ThrowAsync<ResultAssertionException>();
        await generic.Should().ThrowAsync<ResultAssertionException>();
        await typed.Should().ThrowAsync<ResultAssertionException>();
    }

    /// <summary>
    /// GIVEN a null task receiver
    /// WHEN any Task-based helper is awaited
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the receiver.
    /// </summary>
    [Fact]
    public async Task TaskHelpers_WithNullReceiver_ShouldThrowArgumentNullException()
    {
        Task<Result>? nullUnit = null;
        Task<Result<int>>? nullGeneric = null;
        Task<Result<int, DomainError>>? nullTyped = null;

        Func<Task> unitSucceed = async () => await nullUnit!.ShouldSucceedAsync();
        Func<Task> unitFail = async () => await nullUnit!.ShouldFailAsync();
        Func<Task> genericSucceed = async () => await nullGeneric!.ShouldSucceedAsync();
        Func<Task> genericFail = async () => await nullGeneric!.ShouldFailAsync();
        Func<Task> typedSucceed = async () => await nullTyped!.ShouldSucceedAsync();
        Func<Task> typedFail = async () => await nullTyped!.ShouldFailAsync();
        Func<Task> typedSucceedDescribed = async () =>
            await nullTyped!.ShouldSucceedAsync(error => error.ToString() ?? string.Empty);

        await unitSucceed.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await unitFail.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await genericSucceed.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await genericFail.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await typedSucceed.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await typedFail.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        await typedSucceedDescribed.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
    }

    /// <summary>
    /// GIVEN a faulted task or an already-cancelled task
    /// WHEN an async helper awaits it
    /// THEN the task's own exception MUST propagate unchanged instead of becoming an assertion
    /// failure.
    /// </summary>
    [Fact]
    public async Task TaskHelpers_WithFaultedOrCancelledTask_ShouldPropagateTheException()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var faulted = async () => await Task.FromException<Result>(new InvalidOperationException("boom")).ShouldSucceedAsync();
        var cancelled = async () => await Task.FromCanceled<Result<int>>(source.Token).ShouldFailAsync();

        await faulted.Should().ThrowAsync<InvalidOperationException>();
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// GIVEN successful value tasks over every tier
    /// WHEN <c>ShouldSucceedAsync</c> awaits them
    /// THEN each MUST return the payload the synchronous helper returns.
    /// </summary>
    [Fact]
    public async Task ValueTaskShouldSucceedAsync_OnSuccess_ShouldReturnThePayload()
    {
        (await new ValueTask<Result>(Result.Success()).ShouldSucceedAsync()).IsSuccess.Should().BeTrue();
        (await new ValueTask<Result<int>>(Result<int>.Success(42)).ShouldSucceedAsync()).Should().Be(42);
        (await new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Success(42)).ShouldSucceedAsync()).Should().Be(42);
    }

    /// <summary>
    /// GIVEN failed value tasks over every tier
    /// WHEN <c>ShouldSucceedAsync</c> awaits them
    /// THEN each MUST throw with the carried error described in the message.
    /// </summary>
    [Fact]
    public async Task ValueTaskShouldSucceedAsync_OnFailure_ShouldThrowWithTheError()
    {
        var unit = new ValueTask<Result>(Result.Failure(Error.NotFound("user.missing")));
        var generic = new ValueTask<Result<int>>(Result<int>.Failure(Error.Conflict("duplicate")));
        var typed = new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Failure(new DomainError(404, "missing")));

        var unitSucceed = () => unit.ShouldSucceedAsync();
        var genericSucceed = () => generic.ShouldSucceedAsync();
        var typedSucceed = () => typed.ShouldSucceedAsync();

        (await unitSucceed.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("user.missing");
        (await genericSucceed.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("duplicate");
        (await typedSucceed.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("404");
    }

    /// <summary>
    /// GIVEN failed value tasks over every tier
    /// WHEN <c>ShouldFailAsync</c> awaits them
    /// THEN each MUST return the exact error the awaited result carries, and
    /// <c>default(ValueTask&lt;Result&gt;)</c> MUST fail carrying <see cref="Error.None"/>.
    /// </summary>
    [Fact]
    public async Task ValueTaskShouldFailAsync_OnFailure_ShouldReturnTheError()
    {
        var expected = Error.Unauthorized("denied");
        var typed = new DomainError(403, "forbidden");

        (await new ValueTask<Result>(Result.Failure(expected)).ShouldFailAsync()).Should().Be(expected);
        (await new ValueTask<Result<int>>(Result<int>.Failure(expected)).ShouldFailAsync()).Should().Be(expected);
        (await new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Failure(typed)).ShouldFailAsync())
            .Should().Be(typed);
        (await default(ValueTask<Result>).ShouldFailAsync()).Should().Be(Error.None);
    }

    /// <summary>
    /// GIVEN successful value tasks over every tier
    /// WHEN <c>ShouldFailAsync</c> awaits them
    /// THEN each MUST throw instead of returning a success.
    /// </summary>
    [Fact]
    public async Task ValueTaskShouldFailAsync_OnSuccess_ShouldThrow()
    {
        var unit = () => new ValueTask<Result>(Result.Success()).ShouldFailAsync();
        var generic = () => new ValueTask<Result<int>>(Result<int>.Success(1)).ShouldFailAsync();
        var typed = () => new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Success(1)).ShouldFailAsync();

        await unit.Should().ThrowAsync<ResultAssertionException>();
        await generic.Should().ThrowAsync<ResultAssertionException>();
        await typed.Should().ThrowAsync<ResultAssertionException>();
    }

    /// <summary>
    /// GIVEN a typed result with a describer
    /// WHEN the synchronous, Task and ValueTask <c>ShouldSucceed</c> overloads assert a failure
    /// THEN the message MUST use the describer's rendering, the describer MUST run at most once, and
    /// on success it MUST NOT run at all; a null describer MUST throw
    /// <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public async Task TypedShouldSucceed_WithDescriber_ShouldRenderTheCustomDescription()
    {
        var calls = 0;
        Func<DomainError, string> describe = error =>
        {
            calls++;
            return $"[{error.Code}:{error.Message}]";
        };

        Action syncFailure = () => _ = Result<int, DomainError>.Failure(new DomainError(404, "missing"))
            .ShouldSucceed(describe);
        Action syncSuccess = () => _ = Result<int, DomainError>.Success(1).ShouldSucceed(describe);

        syncFailure.Should().Throw<ResultAssertionException>()
            .Which.Message.Should().Contain("[404:missing]")
            .And.NotContain("404, missing");
        syncSuccess.Should().NotThrow();
        calls.Should().Be(1);

        var taskFailure = () => Task.FromResult(Result<int, DomainError>.Failure(new DomainError(409, "taken")))
            .ShouldSucceedAsync(describe);
        var valueTaskFailure = () => new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Failure(new DomainError(400, "bad")))
            .ShouldSucceedAsync(describe);

        (await taskFailure.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("[409:taken]");
        (await valueTaskFailure.Should().ThrowAsync<ResultAssertionException>())
            .Which.Message.Should().Contain("[400:bad]");
        calls.Should().Be(3);

        var described = await Task.FromResult(Result<int, DomainError>.Success(7)).ShouldSucceedAsync(describe);
        described.Should().Be(7);
        calls.Should().Be(3);

        Action nullDescriber = () => _ = Result<int, DomainError>.Success(1).ShouldSucceed(null!);
        Func<Task> nullTaskDescriber = async () =>
            await Task.FromResult(Result<int, DomainError>.Success(1)).ShouldSucceedAsync(null!);
        Func<Task> nullValueTaskDescriber = async () =>
            await new ValueTask<Result<int, DomainError>>(Result<int, DomainError>.Success(1)).ShouldSucceedAsync(null!);

        nullDescriber.Should().Throw<ArgumentNullException>().WithParameterName("describe");
        await nullTaskDescriber.Should().ThrowAsync<ArgumentNullException>().WithParameterName("describe");
        await nullValueTaskDescriber.Should().ThrowAsync<ArgumentNullException>().WithParameterName("describe");
    }

    /// <summary>A typed error the async assertion tests project.</summary>
    /// <param name="Code">The error code.</param>
    /// <param name="Message">The error message.</param>
    private readonly record struct DomainError(int Code, string Message);
}
