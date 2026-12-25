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
        Tags =
        [
            new("mediator.request", "CreateOrder"),
            new("resul_tus.success", "custom"),
            new("resul_tus.error_type", "FakeType"),
            new("resul_tus.error_code", "FakeCode"),
        ],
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
        activity.Tags.Should().NotContainKey("resul_tus.error_type");
        activity.Tags.Should().NotContainKey("resul_tus.error_code");
    }

    /// <summary>Failure writes the real reserved error tags, preserving unrelated custom tags.</summary>
    [Fact]
    public void MeasureFailure_WithOptions_ShouldOverwriteReservedErrorTags()
    {
        using var collector = new ActivityCollector();
        Func<Result> operation = () => Result.Failure(Error.NotFound("missing"));

        var timed = operation.Measure("DoWork", MediatorOptions);

        timed.Result.IsFailure.Should().BeTrue();
        var activity = collector.Activities.Should().ContainSingle().Subject;
        activity.Tags["mediator.request"].Should().Be("CreateOrder");
        activity.Tags["resul_tus.success"].Should().Be(false);
        activity.Tags["resul_tus.error_type"].Should().Be(nameof(ErrorType.NotFound));
        activity.Tags["resul_tus.error_code"].Should().Be("missing");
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
        collector.Activities[0].Tags.Should().NotContainKey("resul_tus.error_type");
        collector.Activities[0].Tags.Should().NotContainKey("resul_tus.error_code");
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
    /// GIVEN options without tags
    /// WHEN every measure family (sync, Task and ValueTask) runs a success and a throwing
    /// operation
    /// THEN every overload MUST return or rethrow as appropriate and publish the requested kind
    /// when a listener is active.
    /// </summary>
    [Fact]
    public async Task OptionsOverloads_ShouldCoverEveryFamilyOnSuccessAndThrow()
    {
        using var collector = new ActivityCollector();
        var options = new ResultDiagnosticsOptions { ActivityKind = ActivityKind.Server };
        Func<Result> unit = () => Result.Success();
        Func<Task<Result>> taskUnit = () => Task.FromResult(Result.Success());
        Func<ValueTask<Result>> valueTaskUnit = () => ValueTask.FromResult(Result.Success());
        Func<Result<int>> generic = () => Result<int>.Success(1);
        Func<Task<Result<int>>> taskGeneric = () => Task.FromResult(Result<int>.Success(2));
        Func<ValueTask<Result<int>>> valueTaskGeneric = () => ValueTask.FromResult(Result<int>.Success(3));
        Func<Result<int, string>> typed = () => Result<int, string>.Success(4);
        Func<Task<Result<int, string>>> taskTyped = () => Task.FromResult(Result<int, string>.Success(5));
        Func<ValueTask<Result<int, string>>> valueTaskTyped = () => ValueTask.FromResult(Result<int, string>.Success(6));

        unit.Measure("u", options).Result.IsSuccess.Should().BeTrue();
        generic.Measure("g", options).Result.TryGetValue(out var genericValue).Should().BeTrue();
        genericValue.Should().Be(1);
        typed.Measure("t", error => Error.Failure(error), options).Result.TryGetValue(out var typedValue).Should().BeTrue();
        typedValue.Should().Be(4);
        (await taskUnit.MeasureAsync("au", options)).Result.IsSuccess.Should().BeTrue();
        (await taskGeneric.MeasureAsync("ag", options)).Result.TryGetValue(out var taskGenericValue).Should().BeTrue();
        taskGenericValue.Should().Be(2);
        (await taskTyped.MeasureAsync("at", error => Error.Failure(error), options)).Result.TryGetValue(out var taskTypedValue).Should().BeTrue();
        taskTypedValue.Should().Be(5);
        (await valueTaskUnit.MeasureValueTaskAsync("vu", options)).Result.IsSuccess.Should().BeTrue();
        (await valueTaskGeneric.MeasureValueTaskAsync("vg", options)).Result.TryGetValue(out var valueTaskGenericValue).Should().BeTrue();
        valueTaskGenericValue.Should().Be(3);
        (await valueTaskTyped.MeasureValueTaskAsync("vt", error => Error.Failure(error), options)).Result.TryGetValue(out var valueTaskTypedValue).Should().BeTrue();
        valueTaskTypedValue.Should().Be(6);

        Func<Result> failUnit = () => throw new InvalidOperationException("u");
        Func<Result<int>> failGeneric = () => throw new InvalidOperationException("g");
        Func<Result<int, string>> failTyped = () => throw new InvalidOperationException("t");
        Func<Task<Result>> failTaskUnit = () => Task.FromException<Result>(new InvalidOperationException("au"));
        Func<Task<Result<int>>> failTaskGeneric = () => Task.FromException<Result<int>>(new InvalidOperationException("ag"));
        Func<Task<Result<int, string>>> failTaskTyped = () => Task.FromException<Result<int, string>>(new InvalidOperationException("at"));
        Func<ValueTask<Result>> failValueTaskUnit = () => ValueTask.FromException<Result>(new InvalidOperationException("vu"));
        Func<ValueTask<Result<int>>> failValueTaskGeneric = () => ValueTask.FromException<Result<int>>(new InvalidOperationException("vg"));
        Func<ValueTask<Result<int, string>>> failValueTaskTyped = () => ValueTask.FromException<Result<int, string>>(new InvalidOperationException("vt"));

        FluentActions.Invoking(() => failUnit.Measure("u", options)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => failGeneric.Measure("g", options)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => failTyped.Measure("t", _ => Error.Failure("x"), options)).Should().Throw<InvalidOperationException>();
        await FluentActions.Awaiting(() => failTaskUnit.MeasureAsync("au", options)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => failTaskGeneric.MeasureAsync("ag", options)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => failTaskTyped.MeasureAsync("at", _ => Error.Failure("x"), options)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => failValueTaskUnit.MeasureValueTaskAsync("vu", options).AsTask()).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => failValueTaskGeneric.MeasureValueTaskAsync("vg", options).AsTask()).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => failValueTaskTyped.MeasureValueTaskAsync("vt", _ => Error.Failure("x"), options).AsTask()).Should().ThrowAsync<InvalidOperationException>();

        collector.Activities.Should().HaveCount(18);
        collector.Activities.Should().OnlyContain(activity => activity.Kind == ActivityKind.Server);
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
