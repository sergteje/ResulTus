// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging.Tests;

/// <summary>Tests for the ValueTask logging overloads on the unit and generic tiers.</summary>
public class ValueTaskLoggingTests
{
    /// <summary>
    /// GIVEN a ValueTask producing a unit result
    /// WHEN every unit ValueTask verb runs
    /// THEN each writes only for its outcome and returns the result untouched.
    /// </summary>
    [Fact]
    public async Task UnitValueTask_EveryVerb_ShouldLogAndReturnTheResult()
    {
        var logger = new RecordingLogger();

        var successReturned = await new ValueTask<Result>(Result.Success()).LogSuccessValueTaskAsync(logger);
        var noopReturned = await new ValueTask<Result>(Result.Success()).LogFailureValueTaskAsync(logger);
        var allSuccess = await new ValueTask<Result>(Result.Success()).LogAllValueTaskAsync(logger);
        var failureReturned = await new ValueTask<Result>(Result.Failure(Error.NotFound("missing")))
            .LogFailureValueTaskAsync(logger);
        var errorReturned = await new ValueTask<Result>(Result.Failure(Error.Validation("bad")))
            .LogErrorValueTaskAsync(logger);
        var warningReturned = await new ValueTask<Result>(Result.Failure(Error.Conflict("dup")))
            .LogWarningValueTaskAsync(logger);
        var infoReturned = await new ValueTask<Result>(Result.Failure(Error.Timeout("slow")))
            .LogInformationValueTaskAsync(logger);
        var allFailure = await new ValueTask<Result>(Result.Failure(Error.Failure("boom")))
            .LogAllValueTaskAsync(logger);
        var selected = await new ValueTask<Result>(Result.Failure(Error.NotFound("missing")))
            .LogAllValueTaskAsync(logger, _ => LogLevel.Critical);

        successReturned.IsSuccess.Should().BeTrue();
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
        logger.Entries[2].Fields["ResultType"].Should().Be("Result");
        logger.Entries[2].Fields["ErrorCode"].Should().Be("missing");
    }

    /// <summary>
    /// GIVEN a ValueTask producing a generic result
    /// WHEN every generic ValueTask verb runs
    /// THEN each logs through the generic rules and preserves the value.
    /// </summary>
    [Fact]
    public async Task GenericValueTask_EveryVerb_ShouldLogAndReturnTheResult()
    {
        var logger = new RecordingLogger();

        var successReturned = await new ValueTask<Result<int>>(Result<int>.Success(7))
            .LogSuccessValueTaskAsync(logger);
        var noopReturned = await new ValueTask<Result<int>>(Result<int>.Success(7))
            .LogFailureValueTaskAsync(logger);
        var allSuccess = await new ValueTask<Result<int>>(Result<int>.Success(7))
            .LogAllValueTaskAsync(logger);
        var failureReturned = await new ValueTask<Result<int>>(Result<int>.Failure(Error.NotFound("missing")))
            .LogFailureValueTaskAsync(logger);
        var errorReturned = await new ValueTask<Result<int>>(Result<int>.Failure(Error.Validation("bad")))
            .LogErrorValueTaskAsync(logger);
        var warningReturned = await new ValueTask<Result<int>>(Result<int>.Failure(Error.Conflict("dup")))
            .LogWarningValueTaskAsync(logger);
        var infoReturned = await new ValueTask<Result<int>>(Result<int>.Failure(Error.Timeout("slow")))
            .LogInformationValueTaskAsync(logger);
        var allFailure = await new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom")))
            .LogAllValueTaskAsync(logger);
        var selected = await new ValueTask<Result<int>>(Result<int>.Failure(Error.NotFound("missing")))
            .LogAllValueTaskAsync(logger, _ => LogLevel.Critical);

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
        logger.Entries[0].Fields["ResultType"].Should().Be("Int32");
        logger.Entries[0].Level.Should().Be(LogLevel.Debug);
        logger.Entries[2].Fields["ErrorCode"].Should().Be("missing");
    }

    /// <summary>
    /// GIVEN a successful ValueTask
    /// WHEN the selector overload runs
    /// THEN the selector is not invoked and the success level is used.
    /// </summary>
    [Fact]
    public async Task ValueTaskSelector_OnSuccess_ShouldNotInvokeIt()
    {
        var logger = new RecordingLogger();
        var invoked = false;

        await new ValueTask<Result>(Result.Success()).LogAllValueTaskAsync(logger, _ =>
        {
            invoked = true;
            return LogLevel.Critical;
        });

        invoked.Should().BeFalse();
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Debug);
    }

    /// <summary>
    /// GIVEN null logger or selector arguments
    /// WHEN any unit/generic ValueTask overload is called
    /// THEN it throws <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public async Task ValueTaskNullArguments_ShouldThrow()
    {
        var logger = new RecordingLogger();
        Func<Error, LogLevel> nullSelector = null!;

        var calls = new List<Func<Task>>
        {
            () => new ValueTask<Result>(Result.Success()).LogSuccessValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogFailureValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogErrorValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogWarningValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogInformationValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Success()).LogAllValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogAllValueTaskAsync(null!, _ => LogLevel.Error).AsTask(),
            () => new ValueTask<Result>(Result.Failure(Error.Failure("boom"))).LogAllValueTaskAsync(logger, nullSelector).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Success(1)).LogSuccessValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogFailureValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogErrorValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogWarningValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogInformationValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Success(1)).LogAllValueTaskAsync(null!).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogAllValueTaskAsync(null!, _ => LogLevel.Error).AsTask(),
            () => new ValueTask<Result<int>>(Result<int>.Failure(Error.Failure("boom"))).LogAllValueTaskAsync(logger, nullSelector).AsTask(),
        };

        foreach (var call in calls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }
    }
}
