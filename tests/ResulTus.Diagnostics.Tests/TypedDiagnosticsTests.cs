// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Diagnostics.Tests;

/// <summary>
/// Tests for the typed-result and ValueTask measurement overloads and for the ErrorType metric
/// overload.
/// </summary>
[Collection(DiagnosticsCollection.Name)]
public class TypedDiagnosticsTests
{
    private const string OutcomeCounter = "resul_tus.result.outcomes";
    private const string DurationHistogram = "resul_tus.result.duration";
    private const string OutcomeTag = "outcome";
    private const string ErrorTypeTag = "error_type";
    private const string SuccessTag = "resul_tus.success";
    private const string ActivityErrorTypeTag = "resul_tus.error_type";
    private const string ActivityErrorCodeTag = "resul_tus.error_code";

    private sealed record TestError(string Code, string? Message)
    {
        internal Error ToError() => Error.NotFound(Code, Message);
    }

    private static Error Project(TestError error) => error.ToError();

    /// <summary>
    /// GIVEN a successful typed operation
    /// WHEN it is measured
    /// THEN it runs once, returns the untouched typed result and never invokes the projector.
    /// </summary>
    [Fact]
    public void MeasureTyped_OnSuccess_ShouldReturnResultAndSkipProjector()
    {
        var calls = 0;
        var projected = false;
        Func<Result<int, TestError>> operation = () =>
        {
            calls++;
            return Result<int, TestError>.Success(42);
        };

        var timed = operation.Measure("DoWork", error =>
        {
            projected = true;
            return Project(error);
        });

        calls.Should().Be(1);
        projected.Should().BeFalse();
        timed.Result.IsSuccess.Should().BeTrue();
        timed.Result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);
        timed.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
    }

    /// <summary>
    /// GIVEN a failed typed operation
    /// WHEN it is measured
    /// THEN the projected error drives events, activity tags and metrics while the typed error
    /// survives on the returned result.
    /// </summary>
    [Fact]
    public void MeasureTyped_OnFailure_ShouldPublishTheProjectedError()
    {
        using var observer = new EventObserver();
        using var activities = new ActivityCollector();
        using var metrics = new MeterCollector();
        var projections = 0;
        Func<Result<int, TestError>> operation = () =>
            Result<int, TestError>.Failure(new TestError("USER_MISSING", "not there"));

        var timed = operation.Measure("DoWork", error =>
        {
            projections++;
            return Project(error);
        });

        projections.Should().Be(1);
        timed.Result.IsFailure.Should().BeTrue();
        timed.Result.TryGetError(out var error).Should().BeTrue();
        error.Should().Be(new TestError("USER_MISSING", "not there"));

        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.IsSuccess.Should().BeFalse();
        completed.ErrorType.Should().Be(ErrorType.NotFound);
        completed.ErrorCode.Should().Be("USER_MISSING");

        var activity = activities.Activities.Should().ContainSingle().Subject;
        activity.Tags[SuccessTag].Should().Be(false);
        activity.Tags[ActivityErrorTypeTag].Should().Be(nameof(ErrorType.NotFound));
        activity.Tags[ActivityErrorCodeTag].Should().Be("USER_MISSING");
        activity.Status.Should().Be(ActivityStatusCode.Error);
        activity.StatusDescription.Should().Be("not there");

        var counted = metrics.For(OutcomeCounter).Should().ContainSingle().Subject;
        counted.Tags[OutcomeTag].Should().Be("failure");
        counted.Tags[ErrorTypeTag].Should().Be(nameof(ErrorType.NotFound));
        metrics.For(DurationHistogram).Should().ContainSingle();
    }

    /// <summary>
    /// GIVEN a typed operation that throws
    /// WHEN it is measured
    /// THEN the exception is rethrown, the projector is not invoked and the failure is recorded as
    /// Unexpected with the exception code.
    /// </summary>
    [Fact]
    public void MeasureTyped_WhenOperationThrows_ShouldRecordUnexpectedAndSkipProjector()
    {
        using var observer = new EventObserver();
        var projected = false;
        Func<Result<int, TestError>> operation = () => throw new InvalidOperationException("boom");

        var act = () => operation.Measure("DoWork", error =>
        {
            projected = true;
            return Project(error);
        });

        act.Should().Throw<InvalidOperationException>().WithMessage("boom");
        projected.Should().BeFalse();
        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.Unexpected);
        completed.ErrorCode.Should().Be("exception");
    }

    /// <summary>
    /// GIVEN typed Task operations
    /// WHEN success and failure are measured asynchronously
    /// THEN the elapsed time and typed result come back and the projected error feeds the events.
    /// </summary>
    [Fact]
    public async Task MeasureAsyncTyped_ShouldMeasureSuccessAndFailure()
    {
        using var observer = new EventObserver();
        var projections = 0;
        Func<Task<Result<int, TestError>>> success = () =>
            Task.FromResult(Result<int, TestError>.Success(7));
        Func<Task<Result<string, TestError>>> failure = () =>
            Task.FromResult(Result<string, TestError>.Failure(new TestError("MISSING", "gone")));

        var succeeded = await success.MeasureAsync("Success", error =>
        {
            projections++;
            return Project(error);
        });
        var failed = await failure.MeasureAsync("Failure", error =>
        {
            projections++;
            return Project(error);
        });

        projections.Should().Be(1);
        succeeded.Result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(7);
        succeeded.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        failed.Result.IsFailure.Should().BeTrue();
        failed.Result.TryGetError(out var error).Should().BeTrue();
        error.Should().Be(new TestError("MISSING", "gone"));

        var completed = observer.Events[3].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.NotFound);
        completed.ErrorCode.Should().Be("MISSING");
    }

    /// <summary>
    /// GIVEN a typed Task operation that throws
    /// WHEN it is measured asynchronously
    /// THEN the exception is rethrown, the projector is skipped and the failure is recorded.
    /// </summary>
    [Fact]
    public async Task MeasureAsyncTyped_WhenOperationThrows_ShouldRecordUnexpectedAndSkipProjector()
    {
        using var observer = new EventObserver();
        var projected = false;
        Func<Task<Result<int, TestError>>> operation = () => throw new InvalidOperationException("async boom");

        var act = () => operation.MeasureAsync("DoWork", error =>
        {
            projected = true;
            return Project(error);
        });

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("async boom");
        projected.Should().BeFalse();
        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.Unexpected);
    }

    /// <summary>
    /// GIVEN a generic ValueTask operation that throws
    /// WHEN it is measured asynchronously
    /// THEN the exception is rethrown and the failure is recorded.
    /// </summary>
    [Fact]
    public async Task MeasureValueTaskGeneric_WhenOperationThrows_ShouldRecordUnexpected()
    {
        using var observer = new EventObserver();
        Func<ValueTask<Result<int>>> operation = () => throw new InvalidOperationException("generic vt boom");

        var act = () => operation.MeasureValueTaskAsync("DoWork").AsTask();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("generic vt boom");
        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.Unexpected);
    }

    /// <summary>
    /// GIVEN a typed ValueTask operation that throws
    /// WHEN it is measured asynchronously
    /// THEN the exception is rethrown, the projector is skipped and the failure is recorded.
    /// </summary>
    [Fact]
    public async Task MeasureValueTaskTyped_WhenOperationThrows_ShouldRecordUnexpectedAndSkipProjector()
    {
        using var observer = new EventObserver();
        var projected = false;
        Func<ValueTask<Result<int, TestError>>> operation = () => throw new InvalidOperationException("typed vt boom");

        var act = () => operation.MeasureValueTaskAsync("DoWork", error =>
        {
            projected = true;
            return Project(error);
        }).AsTask();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("typed vt boom");
        projected.Should().BeFalse();
        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.Unexpected);
    }

    /// <summary>
    /// GIVEN typed ValueTask operations
    /// WHEN success and failure are measured asynchronously
    /// THEN the typed result and elapsed time come back and the projected error feeds the activity.
    /// </summary>
    [Fact]
    public async Task MeasureValueTaskTyped_ShouldMeasureSuccessAndFailure()
    {
        using var activities = new ActivityCollector();
        var projections = 0;
        Func<ValueTask<Result<int, TestError>>> success = () =>
            new(Result<int, TestError>.Success(9));
        Func<ValueTask<Result<int, TestError>>> failure = () =>
            new(Result<int, TestError>.Failure(new TestError("USER_MISSING", "gone")));

        var succeeded = await success.MeasureValueTaskAsync("Success", error =>
        {
            projections++;
            return Project(error);
        });
        var failed = await failure.MeasureValueTaskAsync("Failure", error =>
        {
            projections++;
            return Project(error);
        });

        projections.Should().Be(1);
        succeeded.Result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(9);
        succeeded.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        failed.Result.TryGetError(out var error).Should().BeTrue();
        error.Should().Be(new TestError("USER_MISSING", "gone"));
        activities.Activities.Should().HaveCount(2);
        activities.Activities[1].Tags[ActivityErrorTypeTag].Should().Be(nameof(ErrorType.NotFound));
        activities.Activities[1].Tags[ActivityErrorCodeTag].Should().Be("USER_MISSING");
    }

    /// <summary>
    /// GIVEN ValueTask unit and generic operations
    /// WHEN they are measured
    /// THEN each is awaited once, measured and returns the untouched result and elapsed time.
    /// </summary>
    [Fact]
    public async Task MeasureValueTask_UnitAndGeneric_ShouldReturnTimedResults()
    {
        var unitCalls = 0;
        var genericCalls = 0;
        Func<ValueTask<Result>> unit = () =>
        {
            unitCalls++;
            return new ValueTask<Result>(Result.Success());
        };
        Func<ValueTask<Result<int>>> generic = () =>
        {
            genericCalls++;
            return new ValueTask<Result<int>>(Result<int>.Success(11));
        };

        var timedUnit = await unit.MeasureValueTaskAsync("Unit");
        var timedGeneric = await generic.MeasureValueTaskAsync("Generic");

        unitCalls.Should().Be(1);
        genericCalls.Should().Be(1);
        timedUnit.Result.IsSuccess.Should().BeTrue();
        timedUnit.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        timedGeneric.Result.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(11);
        timedGeneric.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
    }

    /// <summary>
    /// GIVEN a ValueTask operation that throws
    /// WHEN it is measured
    /// THEN the exception is rethrown and the failure is recorded.
    /// </summary>
    [Fact]
    public async Task MeasureValueTask_WhenOperationThrows_ShouldRecordUnexpected()
    {
        using var observer = new EventObserver();
        Func<ValueTask<Result<int>>> operation = () => throw new InvalidOperationException("boom");

        var act = () => operation.MeasureValueTaskAsync("DoWork").AsTask();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
        var completed = observer.Events[1].Value
            .Should().BeOfType<ResultOperationCompleted>().Subject;
        completed.ErrorType.Should().Be(ErrorType.Unexpected);
    }

    /// <summary>
    /// GIVEN null operation, name or projector arguments
    /// WHEN any measurement overload is called
    /// THEN it throws <see cref="ArgumentNullException"/> before publishing anything.
    /// </summary>
    [Fact]
    public async Task MeasureNullArguments_ShouldThrowBeforePublishing()
    {
        using var observer = new EventObserver();
        Func<Result<int, TestError>> typed = () => Result<int, TestError>.Success(1);
        Func<Task<Result<int, TestError>>> typedTask = () => Task.FromResult(Result<int, TestError>.Success(1));
        Func<ValueTask<Result<int, TestError>>> typedValueTask = () => new(Result<int, TestError>.Success(1));
        Func<ValueTask<Result>> unitValueTask = () => new(Result.Success());
        Func<ValueTask<Result<int>>> genericValueTask = () => new(Result<int>.Success(1));
        Func<TestError, Error> nullProjector = null!;

        var syncCalls = new List<Action>
        {
            () => ((Func<Result<int, TestError>>)null!).Measure("DoWork", Project),
            () => typed.Measure(null!, Project),
            () => typed.Measure("DoWork", nullProjector),
        };
        foreach (var call in syncCalls)
        {
            call.Should().Throw<ArgumentNullException>();
        }

        var taskCalls = new List<Func<Task>>
        {
            () => ((Func<Task<Result<int, TestError>>>)null!).MeasureAsync("DoWork", Project),
            () => typedTask.MeasureAsync(null!, Project),
            () => typedTask.MeasureAsync("DoWork", nullProjector),
            () => ((Func<Task<Result<int, TestError>>>)null!).MeasureAsync("DoWork", Project),
        };
        foreach (var call in taskCalls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }

        var valueTaskCalls = new List<Func<Task>>
        {
            () => ((Func<ValueTask<Result>>)null!).MeasureValueTaskAsync("DoWork").AsTask(),
            () => unitValueTask.MeasureValueTaskAsync(null!).AsTask(),
            () => ((Func<ValueTask<Result<int>>>)null!).MeasureValueTaskAsync("DoWork").AsTask(),
            () => genericValueTask.MeasureValueTaskAsync(null!).AsTask(),
            () => ((Func<ValueTask<Result<int, TestError>>>)null!).MeasureValueTaskAsync("DoWork", Project).AsTask(),
            () => typedValueTask.MeasureValueTaskAsync(null!, Project).AsTask(),
            () => typedValueTask.MeasureValueTaskAsync("DoWork", nullProjector).AsTask(),
        };
        foreach (var call in valueTaskCalls)
        {
            await call.Should().ThrowAsync<ArgumentNullException>();
        }

        observer.Events.Should().BeEmpty();
    }

    /// <summary>
    /// GIVEN the RecordOutcome metric overload
    /// WHEN it records a success and a failure
    /// THEN the bounded tags match the existing Error overload.
    /// </summary>
    [Fact]
    public void RecordOutcome_ShouldRecordBoundedTags()
    {
        using var metrics = new MeterCollector();

        ResultMetrics.RecordOutcome(true, ErrorType.Unexpected, TimeSpan.FromMilliseconds(5));
        ResultMetrics.RecordOutcome(false, ErrorType.Validation, TimeSpan.FromMilliseconds(7));

        var counted = metrics.For(OutcomeCounter);
        counted.Should().HaveCount(2);
        counted[0].Tags[OutcomeTag].Should().Be("success");
        counted[0].Tags.Should().NotContainKey(ErrorTypeTag);
        counted[1].Tags[OutcomeTag].Should().Be("failure");
        counted[1].Tags[ErrorTypeTag].Should().Be(nameof(ErrorType.Validation));
        metrics.For(DurationHistogram).Should().HaveCount(2);
    }
}
