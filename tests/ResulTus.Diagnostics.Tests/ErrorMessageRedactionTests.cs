// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Diagnostics.Tests;

/// <summary>
/// Tests for explicit activity status-description redaction.
/// </summary>
[Collection(DiagnosticsCollection.Name)]
public class ErrorMessageRedactionTests
{
    private const string Secret = "SYNTHETIC_PRIVATE_DETAIL";
    private const string Code = "SAFE_CODE";
    private static readonly ResultDiagnosticsOptions Redacted = new() { SuppressErrorMessages = true };

    /// <summary>
    /// GIVEN every measurement family, WHEN it records a failed result under redaction,
    /// THEN only the span description is suppressed: code, trace context, events and metrics remain.
    /// </summary>
    [Fact]
    public async Task Measure_AllFailureFamiliesWithRedaction_ShouldKeepTheOutcomeAndBoundedTelemetry()
    {
        using var spans = new ActivityCollector();
        using var events = new EventObserver();
        using var metrics = new MeterCollector();
        using var parent = new Activity("parent").Start();
        var error = Error.NotFound(Code, Secret);
        var unit = Result.Failure(error);
        var generic = Result<int>.Failure(error);
        var typed = Result<int, string>.Failure(Secret);
        Func<string, Error> project = message => Error.NotFound(Code, message);
        Func<Result> syncUnit = () => unit;
        Func<Result<int>> syncGeneric = () => generic;
        Func<Result<int, string>> syncTyped = () => typed;
        Func<Task<Result>> taskUnit = () => Task.FromResult(unit);
        Func<Task<Result<int>>> taskGeneric = () => Task.FromResult(generic);
        Func<Task<Result<int, string>>> taskTyped = () => Task.FromResult(typed);
        Func<ValueTask<Result>> valueTaskUnit = () => ValueTask.FromResult(unit);
        Func<ValueTask<Result<int>>> valueTaskGeneric = () => ValueTask.FromResult(generic);
        Func<ValueTask<Result<int, string>>> valueTaskTyped = () => ValueTask.FromResult(typed);

        syncUnit.Measure("u", Redacted).Result.Should().Be(unit);
        syncGeneric.Measure("g", Redacted).Result.Should().Be(generic);
        syncTyped.Measure("t", project, Redacted).Result.Should().Be(typed);
        (await taskUnit.MeasureAsync("au", Redacted)).Result.Should().Be(unit);
        (await taskGeneric.MeasureAsync("ag", Redacted)).Result.Should().Be(generic);
        (await taskTyped.MeasureAsync("at", project, Redacted)).Result.Should().Be(typed);
        (await valueTaskUnit.MeasureValueTaskAsync("vu", Redacted)).Result.Should().Be(unit);
        (await valueTaskGeneric.MeasureValueTaskAsync("vg", Redacted)).Result.Should().Be(generic);
        (await valueTaskTyped.MeasureValueTaskAsync("vt", project, Redacted)).Result.Should().Be(typed);

        spans.Activities.Should().HaveCount(9);
        foreach (var activity in spans.Activities)
        {
            activity.Status.Should().Be(ActivityStatusCode.Error);
            activity.StatusDescription.Should().BeNull();
            activity.ParentId.Should().Be(parent.Id);
            activity.Tags["resul_tus.error_code"].Should().Be(Code);
            activity.Tags["resul_tus.error_type"].Should().Be(nameof(ErrorType.NotFound));
            activity.Tags["resul_tus.success"].Should().Be(false);
            activity.Tags.Values.Should().NotContain(Secret);
        }

        events.Events.Should().HaveCount(18);
        var completed = events.Events.Select(entry => entry.Value).OfType<ResultOperationCompleted>().ToArray();
        completed.Should().HaveCount(9);
        completed.Should().OnlyContain(payload =>
            payload.ErrorCode == Code && payload.ErrorType == ErrorType.NotFound && !payload.IsSuccess);

        metrics.For(ResultMetrics.OutcomeCounterName).Should().HaveCount(9);
        metrics.For(ResultMetrics.DurationHistogramName).Should().HaveCount(9);
        foreach (var measurement in metrics.Measurements)
        {
            measurement.Tags.Should().HaveCount(2);
            measurement.Tags[ResultMetrics.OutcomeTagName].Should().Be(ResultMetrics.FailureOutcome);
            measurement.Tags[ResultMetrics.ErrorTypeTagName].Should().Be(nameof(ErrorType.NotFound));
            measurement.Tags.Values.Should().NotContain(Code);
            measurement.Tags.Values.Should().NotContain(Secret);
        }
    }

    /// <summary>
    /// GIVEN exception-derived errors, thrown exceptions and cancellation,
    /// WHEN measured under redaction, THEN no span describes the exception message and exceptions
    /// still propagate unchanged.
    /// </summary>
    [Fact]
    public async Task Measure_Redaction_ShouldSuppressExceptionMessagesWithoutChangingControlFlow()
    {
        using var spans = new ActivityCollector();
        var exception = new InvalidOperationException(Secret);
        var projectedError = Error.FromException(exception);
        Func<Result> projected = () => Result.Failure(projectedError);
        projected.Measure("projected", Redacted).Result.IsFailure.Should().BeTrue();

        Func<Result<int>> throwing = () => throw exception;
        FluentActions.Invoking(() => throwing.Measure("throwing", Redacted))
            .Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(exception);

        Func<Task<Result>> asyncThrowing = () => Task.FromException<Result>(exception);
        var thrown = await FluentActions.Awaiting(() => asyncThrowing.MeasureAsync("async-throwing", Redacted))
            .Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(exception);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Func<ValueTask<Result<int, string>>> canceled = () =>
            ValueTask.FromCanceled<Result<int, string>>(cancellation.Token);
        var canceledAction = await FluentActions.Awaiting(
            () => canceled.MeasureValueTaskAsync("canceled", message => Error.Failure(Code, message), Redacted).AsTask())
            .Should().ThrowAsync<OperationCanceledException>();
        canceledAction.Which.CancellationToken.Should().Be(cancellation.Token);

        spans.Activities.Should().HaveCount(4);
        spans.Activities[0].Tags["resul_tus.error_code"].Should().Be(projectedError.Code);
        foreach (var span in spans.Activities.Skip(1))
        {
            span.Tags["resul_tus.error_type"].Should().Be(nameof(ErrorType.Unexpected));
            span.Tags["resul_tus.error_code"].Should().Be("exception");
        }

        spans.Activities.Should().OnlyContain(span =>
            span.Status == ActivityStatusCode.Error && span.StatusDescription == null);
    }

    /// <summary>
    /// GIVEN separate concurrent operations and policies, WHEN they stop,
    /// THEN only opted-in status descriptions are omitted, including no-message fallbacks.
    /// </summary>
    [Fact]
    public async Task MeasureAsync_Redaction_ShouldRemainIsolatedAndPreserveDefaults()
    {
        using var spans = new ActivityCollector();
        var privateCall = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ordinaryCall = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<Task<Result>> privateOperation = () => privateCall.Task;
        Func<Task<Result>> ordinaryOperation = () => ordinaryCall.Task;
        var privateMeasured = privateOperation.MeasureAsync("private", Redacted);
        var ordinaryMeasured = ordinaryOperation.MeasureAsync("ordinary", new ResultDiagnosticsOptions());
        var result = Result.Failure(Error.NotFound(Code, Secret));

        privateCall.SetResult(result);
        (await privateMeasured).Result.Should().Be(result);
        ordinaryCall.SetResult(result);
        (await ordinaryMeasured).Result.Should().Be(result);
        Func<Result> noMessage = () => Result.Failure(Error.NotFound(Code));
        noMessage.Measure("without-message", Redacted);
        noMessage.Measure("legacy");
        Func<Result> success = Result.Success;
        success.Measure("success", Redacted);

        spans.Activities[0].StatusDescription.Should().BeNull();
        spans.Activities[1].StatusDescription.Should().Be(Secret);
        spans.Activities[2].StatusDescription.Should().BeNull();
        spans.Activities[3].StatusDescription.Should().Be(Code);
        spans.Activities[4].Status.Should().Be(ActivityStatusCode.Unset);
    }

    /// <summary>
    /// GIVEN no listeners, WHEN suppression is selected, THEN result and exception behavior is
    /// still unchanged.
    /// </summary>
    [Fact]
    public void Measure_RedactionWithoutListeners_ShouldStillReturnTheOriginalResult()
    {
        ResultDiagnostics.ActivitySource.HasListeners().Should().BeFalse();
        var result = Result.Failure(Error.Failure(Code, Secret));
        Func<Result> operation = () => result;
        operation.Measure("failure", Redacted).Result.Should().Be(result);
        Func<Result> throwing = () => throw new InvalidOperationException(Secret);
        FluentActions.Invoking(() => throwing.Measure("throwing", Redacted))
            .Should().Throw<InvalidOperationException>().WithMessage(Secret);
    }
}
