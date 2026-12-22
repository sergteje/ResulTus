// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging.Tests;

/// <summary>Tests for the synchronous typed-result logging overloads.</summary>
public class TypedResultLoggingTests
{
    private static Error Project(TestError error) => error.ToError();

    /// <summary>
    /// GIVEN a successful typed result
    /// WHEN it is logged with <c>LogSuccess</c>
    /// THEN one Debug entry is written without invoking the projector and the typed result survives.
    /// </summary>
    [Fact]
    public void TypedLogSuccess_OnSuccess_ShouldWriteDebugWithoutProjecting()
    {
        var logger = new RecordingLogger();
        var projected = false;
        var result = Result<int, TestError>.Success(42);

        var returned = result.LogSuccess(logger, error =>
        {
            projected = true;
            return Project(error);
        });

        returned.IsSuccess.Should().BeTrue();
        returned.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        projected.Should().BeFalse();
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Debug);
        logger.Entries[0].Fields["ResultType"].Should().Be("Int32");
        logger.Entries[0].Fields["IsSuccess"].Should().Be(true);
    }

    /// <summary>
    /// GIVEN a failed typed result
    /// WHEN it is logged with <c>LogSuccess</c>
    /// THEN nothing is written and the projector is not invoked.
    /// </summary>
    [Fact]
    public void TypedLogSuccess_OnFailure_ShouldWriteNothing()
    {
        var logger = new RecordingLogger();
        var projected = false;

        Result<int, TestError>.Failure(new TestError("missing", null)).LogSuccess(logger, error =>
        {
            projected = true;
            return Project(error);
        });

        projected.Should().BeFalse();
        logger.Entries.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a failed typed result
    /// WHEN it is logged with <c>LogFailure</c>
    /// THEN one Error entry carries the projected error fields and the typed error survives.
    /// </summary>
    [Fact]
    public void TypedLogFailure_OnFailure_ShouldWriteTheProjectedFields()
    {
        var logger = new RecordingLogger();
        var result = Result<string, TestError>.Failure(new TestError("USER_MISSING", "not there"));

        var returned = result.LogFailure(logger, Project);

        returned.IsFailure.Should().BeTrue();
        returned.TryGetError(out var error).Should().BeTrue();
        error.Should().Be(new TestError("USER_MISSING", "not there"));
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Error);
        logger.Entries[0].Fields["IsSuccess"].Should().Be(false);
        logger.Entries[0].Fields["ResultType"].Should().Be("String");
        logger.Entries[0].Fields["ErrorType"].Should().Be(ErrorType.NotFound.ToString());
        logger.Entries[0].Fields["ErrorCode"].Should().Be("USER_MISSING");
        logger.Entries[0].Fields["ErrorMessage"].Should().Be("not there");
    }

    /// <summary>
    /// GIVEN a successful typed result
    /// WHEN it is logged with each failure-level method
    /// THEN nothing is written and the projector is not invoked.
    /// </summary>
    [Fact]
    public void TypedFailureMethods_OnSuccess_ShouldWriteNothing()
    {
        var logger = new RecordingLogger();
        var projected = 0;
        var result = Result<int, TestError>.Success(1);
        Error ProjectCounted(TestError error)
        {
            projected++;
            return Project(error);
        }

        result.LogFailure(logger, ProjectCounted);
        result.LogError(logger, ProjectCounted);
        result.LogWarning(logger, ProjectCounted);
        result.LogInformation(logger, ProjectCounted);

        projected.Should().Be(0);
        logger.Entries.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN a failed typed result
    /// WHEN it is logged with each level-specific failure method
    /// THEN each writes at its own level.
    /// </summary>
    [Fact]
    public void TypedLevelSpecificMethods_ShouldWriteAtTheirLevels()
    {
        var logger = new RecordingLogger();
        var failed = Result<int, TestError>.Failure(new TestError("bad", "invalid"));

        failed.LogError(logger, Project);
        failed.LogWarning(logger, Project);
        failed.LogInformation(logger, Project);

        logger.Entries.Select(entry => entry.Level).Should().Equal(
            LogLevel.Error, LogLevel.Warning, LogLevel.Information);
        logger.Entries.Should().OnlyContain(entry =>
            (string?)entry.Fields["ErrorCode"] == "bad");
    }

    /// <summary>
    /// GIVEN a failure without a projected message
    /// WHEN it is logged with a custom message
    /// THEN the message replaces the rendered text while structured fields stay intact.
    /// </summary>
    [Fact]
    public void TypedCustomMessage_ShouldReplaceTheDefaultText()
    {
        var logger = new RecordingLogger();

        Result<int, TestError>.Failure(new TestError("conflict", null))
            .LogFailure(logger, Project, "saving the order");

        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Message.Should().Be("saving the order");
        logger.Entries[0].Fields["ErrorCode"].Should().Be("conflict");
        logger.Entries[0].Fields.Should().NotContainKey("ErrorMessage");
    }

    /// <summary>
    /// GIVEN a typed result
    /// WHEN <c>LogAll</c> logs success and failure
    /// THEN each writes once at the appropriate level and keeps its typed result.
    /// </summary>
    [Fact]
    public void TypedLogAll_ShouldWriteOncePerOutcome()
    {
        var logger = new RecordingLogger();
        var success = Result<int, TestError>.Success(7);
        var failure = Result<int, TestError>.Failure(new TestError("boom", "failed"));

        var returnedSuccess = success.LogAll(logger, Project);
        var returnedFailure = failure.LogAll(logger, Project);

        returnedSuccess.IsSuccess.Should().BeTrue();
        returnedSuccess.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        returnedFailure.IsFailure.Should().BeTrue();
        logger.Entries.Select(entry => entry.Level).Should().Equal(LogLevel.Debug, LogLevel.Error);
        logger.Entries[1].Fields["ErrorCode"].Should().Be("boom");
    }

    /// <summary>
    /// GIVEN a typed result and a level selector
    /// WHEN <c>LogAll</c> runs
    /// THEN the selector receives the projected error on failure and neither selector runs on success.
    /// </summary>
    [Fact]
    public void TypedLogAll_WithSelector_ShouldUseTheProjectedErrorAndSkipSelectorsOnSuccess()
    {
        var logger = new RecordingLogger();
        Error? selectedError = null;
        var projectedOnSuccess = false;

        Result<int, TestError>.Failure(new TestError("missing", null)).LogAll(
            logger,
            Project,
            error =>
            {
                selectedError = error;
                return LogLevel.Warning;
            });

        selectedError.Should().Be(Error.NotFound("missing", null));
        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Warning);

        var successLogger = new RecordingLogger();
        Result<int, TestError>.Success(1).LogAll(
            successLogger,
            error =>
            {
                projectedOnSuccess = true;
                return Project(error);
            },
            _ => LogLevel.Critical);

        projectedOnSuccess.Should().BeFalse();
        successLogger.Entries.Should().ContainSingle();
        successLogger.Entries[0].Level.Should().Be(LogLevel.Debug);
    }

    /// <summary>
    /// GIVEN a disabled logger
    /// WHEN typed overloads log
    /// THEN no entry is written.
    /// </summary>
    [Fact]
    public void TypedDisabledLevel_ShouldWriteNothing()
    {
        var logger = new RecordingLogger { Enabled = false };

        Result<int, TestError>.Success(1).LogSuccess(logger, Project);
        Result<int, TestError>.Failure(new TestError("bad", null)).LogAll(logger, Project);

        logger.Entries.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN null logger, projector or selector arguments
    /// WHEN any typed synchronous overload is called
    /// THEN it throws <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public void TypedSyncNullArguments_ShouldThrow()
    {
        var logger = new RecordingLogger();
        var failed = Result<int, TestError>.Failure(new TestError("bad", null));
        Func<TestError, Error> nullProjector = null!;
        Func<Error, LogLevel> nullSelector = null!;

        var calls = new List<Action>
        {
            () => failed.LogSuccess(null!, Project),
            () => failed.LogSuccess(logger, nullProjector),
            () => failed.LogFailure(null!, Project),
            () => failed.LogFailure(logger, nullProjector),
            () => failed.LogError(null!, Project),
            () => failed.LogError(logger, nullProjector),
            () => failed.LogWarning(null!, Project),
            () => failed.LogWarning(logger, nullProjector),
            () => failed.LogInformation(null!, Project),
            () => failed.LogInformation(logger, nullProjector),
            () => failed.LogAll(null!, Project),
            () => failed.LogAll(logger, nullProjector),
            () => failed.LogAll(null!, Project, _ => LogLevel.Error),
            () => failed.LogAll(logger, nullProjector, _ => LogLevel.Error),
            () => failed.LogAll(logger, Project, nullSelector),
        };

        foreach (var call in calls)
        {
            call.Should().Throw<ArgumentNullException>();
        }
    }
}
