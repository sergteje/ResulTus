// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace ResulTus.Diagnostics.Tests;

/// <summary>
/// Tests for <see cref="ResultDiagnosticsOptions"/>: the activity kind and custom tags on the
/// measure overloads, and their limits (reserved tags and metrics stay untouched).
/// </summary>
[Collection(DiagnosticsCollection.Name)]
public class ActivityOptionsTests
{
    private static readonly ResultDiagnosticsOptions MediatorOptions = new()
    {
        ActivityKind = ActivityKind.Server,
        Tags = [new("mediator.request", "CreateOrder"), new("resul_tus.success", "custom")],
    };

    /// <summary>
    /// GIVEN options with a kind and custom tags
    /// WHEN a unit operation is measured with them
    /// THEN the activity MUST carry the requested kind and tags, and the library outcome tag MUST
    /// overwrite a custom tag with the same reserved key.
    /// </summary>
    [Fact]
    public void Measure_WithOptions_ShouldApplyKindAndTags()
    {
        using var collector = new ActivityCollector();
        Func<Result> operation = () => Result.Success();

        var timed = operation.Measure("DoWork", MediatorOptions);

        timed.Result.IsSuccess.Should().BeTrue();
        var activity = collector.Activities.Should().ContainSingle().Subject;
        activity.Kind.Should().Be(ActivityKind.Server);
        activity.Tags["mediator.request"].Should().Be("CreateOrder");
        activity.Tags["resul_tus.success"].Should().Be(true);
    }

    /// <summary>
    /// GIVEN options with custom tags
    /// WHEN generic and typed asynchronous operations are measured with them
    /// THEN every activity MUST inherit the kind and tags and keep the outcome tags.
    /// </summary>
    [Fact]
    public async Task AsyncMeasures_WithOptions_ShouldApplyKindAndTags()
    {
        using var collector = new ActivityCollector();

        Func<Task<Result<int>>> taskOperation = () => Task.FromResult(Result<int>.Success(1));
        await taskOperation.MeasureAsync("TaskWork", MediatorOptions);

        Func<ValueTask<Result<string, string>>> valueTaskOperation = () =>
            ValueTask.FromResult(Result<string, string>.Success("ok"));
        await valueTaskOperation.MeasureValueTaskAsync(
            "ValueTaskWork",
            error => Error.Failure(error),
            new ResultDiagnosticsOptions
            {
                ActivityKind = ActivityKind.Consumer,
                Tags = [new("mediator.request", "GetOrder")],
            });

        collector.Activities.Should().HaveCount(2);
        collector.Activities[0].Kind.Should().Be(ActivityKind.Server);
        collector.Activities[0].Tags["mediator.request"].Should().Be("CreateOrder");
        collector.Activities[0].Tags["resul_tus.success"].Should().Be(true);
        collector.Activities[1].Kind.Should().Be(ActivityKind.Consumer);
        collector.Activities[1].Tags["mediator.request"].Should().Be("GetOrder");
        collector.Activities[1].Tags["resul_tus.success"].Should().Be(true);
    }

    /// <summary>
    /// GIVEN options and no listener
    /// WHEN every measure family runs
    /// THEN the operations MUST still run once and return their results without needing an activity.
    /// </summary>
    [Fact]
    public async Task Options_WithoutListener_ShouldStillRunTheOperation()
    {
        var calls = 0;
        Func<Result> unit = () =>
        {
            calls++;
            return Result.Success();
        };
        Func<Task<Result<int>>> task = () =>
        {
            calls++;
            return Task.FromResult(Result<int>.Success(2));
        };
        Func<ValueTask<Result<string, string>>> typed = () =>
        {
            calls++;
            return ValueTask.FromResult(Result<string, string>.Failure("bad"));
        };
        var options = new ResultDiagnosticsOptions
        {
            ActivityKind = ActivityKind.Producer,
            Tags = [new("mediator.request", "DoWork")],
        };

        unit.Measure("Unit", options).Result.IsSuccess.Should().BeTrue();
        (await task.MeasureAsync("Task", options)).Result.GetValueOrDefault().Should().Be(2);
        var timed = await typed.MeasureValueTaskAsync("Typed", error => Error.Failure(error), options);
        timed.Result.IsFailure.Should().BeTrue();
        calls.Should().Be(3);
    }

    /// <summary>
    /// GIVEN null options
    /// WHEN any measure overload runs, even on a success
    /// THEN it MUST throw <see cref="ArgumentNullException"/> naming the options argument.
    /// </summary>
    [Fact]
    public async Task Measure_WithNullOptions_ShouldThrow()
    {
        Func<Result> unit = () => Result.Success();
        Func<Task<Result>> task = () => Task.FromResult(Result.Success());
        Func<ValueTask<Result>> valueTask = () => ValueTask.FromResult(Result.Success());
        Func<Result<int, string>> typed = () => Result<int, string>.Success(1);

        Func<Result<int>> generic = () => Result<int>.Success(1);
        Func<Task<Result<int, string>>> typedTask = () => Task.FromResult(Result<int, string>.Success(1));
        Action sync = () => unit.Measure("DoWork", null!);
        Action syncGeneric = () => generic.Measure("DoWork", null!);
        Action syncTyped = () => typed.Measure("DoWork", error => Error.Failure(error), null!);
        Func<Task> asyncUnit = () => task.MeasureAsync("DoWork", null!);
        Func<Task> asyncTyped = () => typedTask.MeasureAsync("DoWork", error => Error.Failure(error), null!);
        Func<Task> valueTaskUnit = () => valueTask.MeasureValueTaskAsync("DoWork", null!).AsTask();

        sync.Should().Throw<ArgumentNullException>().WithParameterName("options");
        syncGeneric.Should().Throw<ArgumentNullException>().WithParameterName("options");
        syncTyped.Should().Throw<ArgumentNullException>().WithParameterName("options");
        await asyncUnit.Should().ThrowAsync<ArgumentNullException>().WithParameterName("options");
        await asyncTyped.Should().ThrowAsync<ArgumentNullException>().WithParameterName("options");
        await valueTaskUnit.Should().ThrowAsync<ArgumentNullException>().WithParameterName("options");
    }
}
