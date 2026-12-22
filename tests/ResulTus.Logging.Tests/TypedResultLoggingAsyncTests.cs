// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging.Tests;

/// <summary>Tests for the typed Task and ValueTask logging overloads.</summary>
public class TypedResultLoggingAsyncTests
{
    private static Error Project(TestError error) => error.ToError();

    /// <summary>
    /// GIVEN a typed Task source
    /// WHEN every typed async verb runs
    /// THEN each reaches its result, writes through the typed rules and returns the result untouched.
    /// </summary>
    [Fact]
    public async Task TypedTask_EveryVerb_ShouldLogAndReturnTheResult()
    {
        var logger = new RecordingLogger();
        var success = Task.FromResult(Result<int, TestError>.Success(7));
        var failure = Task.FromResult(Result<int, TestError>.Failure(new TestError("missing", "gone")));

        var successReturned = await success.LogSuccessAsync(logger, Project);
        var noopReturned = await success.LogFailureAsync(logger, Project);
        var allSuccess = await success.LogAllAsync(logger, Project);
        var failureReturned = await failure.LogFailureAsync(logger, Project);
        var errorReturned = await failure.LogErrorAsync(logger, Project);
        var warningReturned = await failure.LogWarningAsync(logger, Project);
        var infoReturned = await failure.LogInformationAsync(logger, Project);
        var allFailure = await failure.LogAllAsync(logger, Project);
        var selected = await failure.LogAllAsync(logger, Project, _ => LogLevel.Critical);

        successReturned.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        noopReturned.IsSuccess.Should().BeTrue();
        allSuccess.IsSuccess.Should().BeTrue();
        failureReturned.IsFailure.Should().BeTrue();
        errorReturned.IsFailure.Should().BeTrue();
        warningReturned.IsFailure.Should().BeTrue();
        infoReturned.IsFailure.Should().BeTrue();
        allFailure.IsFailure.Should().BeTrue();
        selected.IsFailure.Should().BeTrue();

        logger.Entries.Select(entry => entry.Level).Should().Equal(
            LogLevel.Debug,
            LogLevel.Debug,
            LogLevel.Error,
            LogLevel.Error,
            LogLevel.Warning,
            LogLevel.Information,
            LogLevel.Error,
            LogLevel.Critical);
        logger.Entries[2].Fields["ErrorCode"].Should().Be("missing");
        logger.Entries[2].Fields["ErrorMessage"].Should().Be("gone");
        logger.Entries[2].Fields["ResultType"].Should().Be("Int32");
    }

    /// <summary>
    /// GIVEN a successful typed Task
    /// WHEN the selector overload runs
    /// THEN neither the projector nor the level selector is invoked.
    /// </summary>
    [Fact]
    public async Task TypedTaskSelector_OnSuccess_ShouldNotInvokeSelectors()
    {
        var logger = new RecordingLogger();
        var invoked = false;

        await Task.FromResult(Result<int, TestError>.Success(1)).LogAllAsync(
            logger,
            error =>
            {
                invoked = true;
                return Project(error);
            },
            _ => LogLevel.Critical);

        invoked.Should().BeFalse();
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Debug);
    }

    /// <summary>
    /// GIVEN a typed ValueTask source
    /// WHEN every typed ValueTask verb runs
    /// THEN each reaches its result, writes through the typed rules and returns the result untouched.
    /// </summary>
    [Fact]
    public async Task TypedValueTask_EveryVerb_ShouldLogAndReturnTheResult()
    {
        var logger = new RecordingLogger();
        var success = new ValueTask<Result<int, TestError>>(Result<int, TestError>.Success(7));
        var failure = new ValueTask<Result<int, TestError>>(
            Result<int, TestError>.Failure(new TestError("missing", "gone")));

        var successReturned = await success.LogSuccessValueTaskAsync(logger, Project);
        var noopReturned = await new ValueTask<Result<int, TestError>>(Result<int, TestError>.Success(9))
            .LogFailureValueTaskAsync(logger, Project);
        var allSuccess = await new ValueTask<Result<int, TestError>>(Result<int, TestError>.Success(8))
            .LogAllValueTaskAsync(logger, Project);
        var failureReturned = await failure.LogFailureValueTaskAsync(logger, Project);
        var errorReturned = await new ValueTask<Result<int, TestError>>(
                Result<int, TestError>.Failure(new TestError("bad", null)))
            .LogErrorValueTaskAsync(logger, Project);
        var warningReturned = await new ValueTask<Result<int, TestError>>(
                Result<int, TestError>.Failure(new TestError("warn", null)))
            .LogWarningValueTaskAsync(logger, Project);
        var infoReturned = await new ValueTask<Result<int, TestError>>(
                Result<int, TestError>.Failure(new TestError("info", null)))
            .LogInformationValueTaskAsync(logger, Project);
        var allFailure = await new ValueTask<Result<int, TestError>>(
                Result<int, TestError>.Failure(new TestError("boom", null)))
            .LogAllValueTaskAsync(logger, Project);
        var selected = await new ValueTask<Result<int, TestError>>(
                Result<int, TestError>.Failure(new TestError("select", null)))
            .LogAllValueTaskAsync(logger, Project, _ => LogLevel.Critical);

        successReturned.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        noopReturned.IsSuccess.Should().BeTrue();
        allSuccess.IsSuccess.Should().BeTrue();
        failureReturned.IsFailure.Should().BeTrue();
        errorReturned.IsFailure.Should().BeTrue();
        warningReturned.IsFailure.Should().BeTrue();
        infoReturned.IsFailure.Should().BeTrue();
        allFailure.IsFailure.Should().BeTrue();
        selected.IsFailure.Should().BeTrue();

        logger.Entries.Select(entry => entry.Level).Should().Equal(
            LogLevel.Debug,
            LogLevel.Debug,
            LogLevel.Error,
            LogLevel.Error,
            LogLevel.Warning,
            LogLevel.Information,
            LogLevel.Error,
            LogLevel.Critical);
        logger.Entries[2].Fields["ErrorCode"].Should().Be("missing");
        logger.Entries[2].Fields["ErrorMessage"].Should().Be("gone");
        logger.Entries[2].Fields["ResultType"].Should().Be("Int32");
    }

    /// <summary>
    /// GIVEN a successful typed ValueTask
    /// WHEN the selector overload runs
    /// THEN neither selector is invoked.
    /// </summary>
    [Fact]
    public async Task TypedValueTaskSelector_OnSuccess_ShouldNotInvokeSelectors()
    {
        var logger = new RecordingLogger();
        var invoked = false;

        await new ValueTask<Result<int, TestError>>(Result<int, TestError>.Success(1)).LogAllValueTaskAsync(
            logger,
            error =>
            {
                invoked = true;
                return Project(error);
            },
            _ => LogLevel.Critical);

        invoked.Should().BeFalse();
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Debug);
    }

    /// <summary>
    /// GIVEN null task, logger or selector arguments
    /// WHEN typed async overloads are called
    /// THEN they throw <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public async Task TypedAsyncNullArguments_ShouldThrow()
    {
        var logger = new RecordingLogger();
        var task = Task.FromResult(Result<int, TestError>.Failure(new TestError("bad", null)));
        var valueTask = new ValueTask<Result<int, TestError>>(
            Result<int, TestError>.Failure(new TestError("bad", null)));
        Func<TestError, Error> nullProjector = null!;
        Func<Error, LogLevel> nullSelector = null!;

        var taskCalls = new List<Func<Task>>
        {
            () => ((Task<Result<int, TestError>>)null!).LogSuccessAsync(logger, Project),
            () => task.LogSuccessAsync(null!, Project),
            () => task.LogSuccessAsync(logger, nullProjector),
            () => task.LogFailureAsync(null!, Project),
            () => task.LogFailureAsync(logger, nullProjector),
            () => task.LogErrorAsync(null!, Project),
            () => task.LogErrorAsync(logger, nullProjector),
            () => task.LogWarningAsync(null!, Project),
            () => task.LogWarningAsync(logger, nullProjector),
            () => task.LogInformationAsync(null!, Project),
            () => task.LogInformationAsync(logger, nullProjector),
            () => task.LogAllAsync(null!, Project),
            () => task.LogAllAsync(logger, nullProjector),
            () => task.LogAllAsync(null!, Project, _ => LogLevel.Error),
            () => task.LogAllAsync(logger, nullProjector, _ => LogLevel.Error),
            () => task.LogAllAsync(logger, Project, nullSelector),
        };

        foreach (var call in taskCalls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }

        var valueTaskCalls = new List<Func<Task>>
        {
            () => valueTask.LogSuccessValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogSuccessValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogFailureValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogFailureValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogErrorValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogErrorValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogWarningValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogWarningValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogInformationValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogInformationValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogAllValueTaskAsync(null!, Project).AsTask(),
            () => valueTask.LogAllValueTaskAsync(logger, nullProjector).AsTask(),
            () => valueTask.LogAllValueTaskAsync(null!, Project, _ => LogLevel.Error).AsTask(),
            () => valueTask.LogAllValueTaskAsync(logger, nullProjector, _ => LogLevel.Error).AsTask(),
            () => valueTask.LogAllValueTaskAsync(logger, Project, nullSelector).AsTask(),
        };

        foreach (var call in valueTaskCalls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }
    }
}
