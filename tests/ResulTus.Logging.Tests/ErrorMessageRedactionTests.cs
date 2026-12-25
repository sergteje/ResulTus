// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.Logging;

namespace ResulTus.Logging.Tests;

/// <summary>
/// Tests for the opt-in result message policy at the logger boundary.
/// </summary>
public class ErrorMessageRedactionTests
{
    private const string Secret = "SYNTHETIC_PRIVATE_DETAIL";
    private const string Code = "SAFE_CODE";

    /// <summary>
    /// GIVEN a shared sink, WHEN results are logged with and without suppression,
    /// THEN only the opted-in entries omit the error message, and the original result is unchanged.
    /// </summary>
    [Fact]
    public void Log_WithRedactingLogger_ShouldPreserveTheResultAndOnlySuppressTheMessage()
    {
        var sink = new RecordingLogger();
        var redacting = sink.WithoutResultErrorMessages();
        var original = Result.Failure(Error.NotFound(Code, Secret));

        original.LogFailure(redacting).Should().Be(original);
        original.LogFailure(sink).Should().Be(original);
        Result.Success().LogAll(redacting).IsSuccess.Should().BeTrue();
        Result.Failure(Error.NotFound(Code)).LogFailure(redacting).IsFailure.Should().BeTrue();

        AssertRedacted(sink.Entries[0], Code);
        sink.Entries[0].Fields["ErrorType"].Should().Be(nameof(ErrorType.NotFound));
        sink.Entries[1].Message.Should().Contain(Secret);
        sink.Entries[1].Fields["ErrorMessage"].Should().Be(Secret);
        sink.Entries[2].Fields.Should().HaveCount(2);
        AssertRedacted(sink.Entries[3], Code);
    }

    /// <summary>
    /// GIVEN typed projections and other result forms, WHEN they are logged synchronously or
    /// asynchronously through the same policy, THEN the state and default text are redacted.
    /// </summary>
    [Fact]
    public async Task Log_WithRedactingLogger_ShouldCoverTypedAndAsyncFamilies()
    {
        var sink = new RecordingLogger();
        var redacting = sink.WithoutResultErrorMessages();
        var unit = Result.Failure(Error.Failure(Code, Secret));
        var generic = Result<int>.Failure(Error.Failure(Code, Secret));
        var typed = Result<int, string>.Failure(Secret);
        Func<string, Error> project = error => Error.Failure(Code, error);

        generic.LogAll(redacting).Should().Be(generic);
        typed.LogAll(redacting, project).Should().Be(typed);
        ((IResultOutcome)unit).LogAll(redacting).IsSuccess.Should().BeFalse();
        (await Task.FromResult(unit).LogAllAsync(redacting)).Should().Be(unit);
        (await Task.FromResult(generic).LogAllAsync(redacting)).Should().Be(generic);
        (await Task.FromResult(typed).LogAllAsync(redacting, project)).Should().Be(typed);
        (await ValueTask.FromResult(unit).LogAllValueTaskAsync(redacting)).Should().Be(unit);
        (await ValueTask.FromResult(generic).LogAllValueTaskAsync(redacting)).Should().Be(generic);
        (await ValueTask.FromResult(typed).LogAllValueTaskAsync(redacting, project)).Should().Be(typed);

        sink.Entries.Should().HaveCount(9);
        foreach (var entry in sink.Entries)
        {
            AssertRedacted(entry, Code);
        }
    }

    /// <summary>
    /// GIVEN exception-derived errors and caller-provided log text,
    /// WHEN suppression is enabled, THEN exception messages are omitted but caller text is not
    /// rewritten, and unrelated logger entries are forwarded unchanged.
    /// </summary>
    [Fact]
    public void Log_Redaction_ShouldNotScrubCallerOwnedFieldsOrOtherEntries()
    {
        var sink = new RecordingLogger();
        var redacting = sink.WithoutResultErrorMessages();
        var error = Error.FromException(new InvalidOperationException(Secret));
        var result = Result.Failure(error);

        result.LogAll(redacting);
        result.LogAll(redacting, message: Secret);
        redacting.LogInformation("Caller text {Detail}", Secret);

        AssertRedacted(sink.Entries[0], error.Code);
        sink.Entries[1].Fields.Should().NotContainKey("ErrorMessage");
        sink.Entries[1].Message.Should().Be(Secret);
        sink.Entries[2].Fields["Detail"].Should().Be(Secret);
        sink.Entries[2].Message.Should().Contain(Secret);
    }

    /// <summary>
    /// GIVEN two pending calls with different scoped policies, WHEN they complete,
    /// THEN one policy cannot leak into the other.
    /// </summary>
    [Fact]
    public async Task LogAsync_Redaction_ShouldBeIsolatedBetweenPendingCalls()
    {
        var sink = new RecordingLogger();
        var redacting = sink.WithoutResultErrorMessages();
        var privateCall = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ordinaryCall = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var privateLogged = privateCall.Task.LogAllAsync(redacting);
        var ordinaryLogged = ordinaryCall.Task.LogAllAsync(sink);
        var result = Result.Failure(Error.NotFound(Code, Secret));

        privateCall.SetResult(result);
        (await privateLogged).Should().Be(result);
        ordinaryCall.SetResult(result);
        (await ordinaryLogged).Should().Be(result);

        AssertRedacted(sink.Entries[0], Code);
        sink.Entries[1].Fields["ErrorMessage"].Should().Be(Secret);
    }

    /// <summary>
    /// GIVEN a disabled sink and faulted or canceled asynchronous results,
    /// WHEN using redaction, THEN the existing level and exception contracts are preserved.
    /// </summary>
    [Fact]
    public async Task Redaction_ShouldForwardLevelChecksAndPreserveExceptionAndCancellation()
    {
        var sink = new RecordingLogger { Enabled = false };
        var redacting = sink.WithoutResultErrorMessages();
        var result = Result.Failure(Error.Failure(Code, Secret));
        result.LogAll(redacting).Should().Be(result);
        redacting.IsEnabled(LogLevel.Error).Should().BeFalse();
        redacting.BeginScope("scope").Should().BeNull();
        redacting.WithoutResultErrorMessages().Should().BeSameAs(redacting);

        var exception = new InvalidOperationException(Secret);
        var thrown = await FluentActions.Awaiting(
            () => Task.FromException<Result>(exception).LogAllAsync(redacting))
            .Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(exception);
        await FluentActions.Awaiting(
            () => Task.FromCanceled<Result>(new CancellationToken(true)).LogAllAsync(redacting))
            .Should().ThrowAsync<OperationCanceledException>();

        sink.Entries.Should().BeEmpty();
        FluentActions.Invoking(() => ((ILogger)null!).WithoutResultErrorMessages())
            .Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    private static void AssertRedacted(LogEntry entry, string code)
    {
        entry.Fields.Should().NotContainKey("ErrorMessage");
        entry.Fields["ErrorCode"].Should().Be(code);
        entry.Fields["IsSuccess"].Should().Be(false);
        entry.Message.Should().NotContain(Secret).And.Contain(code);
    }
}
