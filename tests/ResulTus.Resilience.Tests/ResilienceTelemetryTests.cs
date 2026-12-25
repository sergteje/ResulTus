// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading.Tasks;

namespace ResulTus.Resilience.Tests;

/// <summary>Opt-in ActivitySource and Meter telemetry emitted by policies.</summary>
public class ResilienceTelemetryTests
{
    private sealed record ActivitySnapshot(string Name, Dictionary<string, string?> Tags, string[] Events);

    private sealed record MeasurementSnapshot(string Name, double Value, Dictionary<string, string?> Tags);

    private sealed class TelemetryCapture : IDisposable
    {
        private readonly ActivityListener _activityListener;
        private readonly MeterListener _meterListener;

        internal TelemetryCapture()
        {
            _activityListener = new ActivityListener
            {
                ShouldListenTo = static source => source.Name == "ResulTus.Resilience",
                Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    lock (Activities)
                    {
                        var tags = new Dictionary<string, string?>(StringComparer.Ordinal);
                        foreach (var tag in activity.TagObjects)
                        {
                            tags[tag.Key] = tag.Value?.ToString();
                        }

                        Activities.Add(new ActivitySnapshot(activity.OperationName, tags, activity.Events.Select(item => item.Name).ToArray()));
                    }
                },
            };
            ActivitySource.AddActivityListener(_activityListener);

            _meterListener = new MeterListener
            {
                InstrumentPublished = static (instrument, meter) =>
                {
                    if (instrument.Meter.Name == "ResulTus.Resilience")
                    {
                        meter.EnableMeasurementEvents(instrument);
                    }
                },
            };
            _meterListener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
                Record(instrument.Name, measurement, tags));
            _meterListener.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) =>
                Record(instrument.Name, measurement, tags));
            _meterListener.Start();
        }

        internal List<ActivitySnapshot> Activities { get; } = [];

        internal List<MeasurementSnapshot> Measurements { get; } = [];

        public void Dispose()
        {
            _meterListener.Dispose();
            _activityListener.Dispose();
        }

        private void Record(string name, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            var copy = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var tag in tags)
            {
                copy[tag.Key] = tag.Value?.ToString();
            }

            lock (Measurements)
            {
                Measurements.Add(new MeasurementSnapshot(name, value, copy));
            }
        }
    }

    /// <summary>GIVEN a policy without telemetry WHEN executed THEN nothing is emitted.</summary>
    [Fact]
    public async Task Telemetry_ShouldBeOptIn()
    {
        using var capture = new TelemetryCapture();
        var policy = new ResiliencePolicyBuilder().Build();

        var result = await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1)));

        result.IsSuccess.Should().BeTrue();
        capture.Activities.Should().BeEmpty();
        capture.Measurements.Should().BeEmpty();
    }

    /// <summary>GIVEN telemetry WHEN retry succeeds on the second attempt THEN activities and metrics describe both attempts.</summary>
    [Fact]
    public async Task Telemetry_ShouldRecordExecutionAttemptsAndBackoff()
    {
        var provider = new TestTimeProvider { AutoFire = true };
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .WithTelemetry("orders")
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();
        var calls = 0;
        using var capture = new TelemetryCapture();

        var result = await policy.RunAsync(_ =>
        {
            calls++;
            return Task.FromResult(calls == 1
                ? Result<int>.Failure(Error.Timeout("T"))
                : Result<int>.Success(5));
        });

        result.IsSuccess.Should().BeTrue();
        calls.Should().Be(2);

        var execution = capture.Activities.Should().ContainSingle(a => a.Name == "Resilience.Execute").Subject;
        execution.Tags["resilience.policy"].Should().Be("orders");
        execution.Tags["resilience.outcome"].Should().Be("success");
        execution.Tags["resilience.attempts"].Should().Be("2");
        execution.Tags.Should().NotContainKey("resilience.error.code");

        var attempts = capture.Activities.Where(a => a.Name == "Resilience.Attempt").OrderBy(a => a.Tags["resilience.attempt"]).ToArray();
        attempts.Should().HaveCount(2);
        attempts[0].Tags["resilience.policy"].Should().Be("orders");
        attempts[0].Tags["resilience.attempt"].Should().Be("1");
        attempts[0].Tags["resilience.outcome"].Should().Be("failure");
        attempts[1].Tags["resilience.attempt"].Should().Be("2");
        attempts[1].Tags["resilience.outcome"].Should().Be("success");

        var executions = capture.Measurements.Where(m => m.Name == "resilience.executions").ToArray();
        executions.Should().ContainSingle();
        executions[0].Value.Should().Be(1);
        executions[0].Tags["resilience.policy"].Should().Be("orders");
        executions[0].Tags["resilience.outcome"].Should().Be("success");

        var attemptMetrics = capture.Measurements.Where(m => m.Name == "resilience.attempts").ToArray();
        attemptMetrics.Should().HaveCount(2);
        attemptMetrics.Should().Contain(m => m.Tags["resilience.outcome"] == "failure");
        attemptMetrics.Should().Contain(m => m.Tags["resilience.outcome"] == "success");

        var durations = capture.Measurements.Where(m => m.Name == "resilience.execution.duration").ToArray();
        durations.Should().ContainSingle();
        durations[0].Value.Should().BeGreaterThanOrEqualTo(0);
        durations[0].Tags["resilience.policy"].Should().Be("orders");
    }

    /// <summary>GIVEN a validation failure WHEN telemetry runs THEN error code and type are tagged.</summary>
    [Fact]
    public async Task Telemetry_ShouldTagErrorCodeAndTypeOnFailure()
    {
        var policy = new ResiliencePolicyBuilder()
            .WithTelemetry("orders")
            .Build();
        using var capture = new TelemetryCapture();

        var result = await policy.RunAsync(_ => Task.FromResult(Result<int>.Failure(Error.Validation("BAD", "bad"))));

        result.IsFailure.Should().BeTrue();
        var execution = capture.Activities.Should().ContainSingle(a => a.Name == "Resilience.Execute").Subject;
        execution.Tags["resilience.outcome"].Should().Be("failure");
        execution.Tags["resilience.error.code"].Should().Be("BAD");
        execution.Tags["resilience.error.type"].Should().Be("Validation");
        execution.Tags["resilience.attempts"].Should().Be("1");

        capture.Measurements.Where(m => m.Name == "resilience.executions")
            .Should().ContainSingle(m => m.Tags["resilience.outcome"] == "failure");
    }

    /// <summary>GIVEN an open circuit WHEN telemetry runs THEN the rejection is recorded without attempts.</summary>
    [Fact]
    public async Task Telemetry_ShouldRecordCircuitOpenWithoutAttempts()
    {
        var provider = new TestTimeProvider();
        var policy = new ResiliencePolicyBuilder()
            .WithTimeProvider(provider)
            .WithTelemetry("orders")
            .CircuitBreaker(failureThreshold: 1, openDuration: TimeSpan.FromSeconds(10))
            .Build();
        using var capture = new TelemetryCapture();

        await policy.RunAsync(_ => Task.FromResult(Result<int>.Failure(Error.Timeout("T"))));
        var rejected = await policy.RunAsync(_ => Task.FromResult(Result<int>.Success(1)));

        rejected.IsFailure.Should().BeTrue();
        var executions = capture.Activities.Where(a => a.Name == "Resilience.Execute").ToArray();
        executions.Should().HaveCount(2);
        var rejectedExecution = executions[1];
        rejectedExecution.Tags["resilience.outcome"].Should().Be("failure");
        rejectedExecution.Tags["resilience.error.code"].Should().Be(ResilienceErrors.CircuitOpenCode);
        rejectedExecution.Tags["resilience.error.type"].Should().Be("Failure");
        rejectedExecution.Tags["resilience.attempts"].Should().Be("0");
    }

    /// <summary>GIVEN caller cancellation WHEN telemetry runs THEN the outcome is canceled.</summary>
    [Fact]
    public async Task Telemetry_ShouldRecordCancellationAsCanceled()
    {
        var policy = new ResiliencePolicyBuilder()
            .WithTelemetry("orders")
            .Build();
        using var source = new CancellationTokenSource();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var capture = new TelemetryCapture();

        var running = policy.ExecuteAsync(async token =>
        {
            started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, token);
            return Result<int>.Success(1);
        }, source.Token).AsTask();

        await started.Task;
        source.Cancel();

        await FluentActions.Awaiting(async () => await running)
            .Should().ThrowAsync<OperationCanceledException>();

        var execution = capture.Activities.Should().ContainSingle(a => a.Name == "Resilience.Execute").Subject;
        execution.Tags["resilience.outcome"].Should().Be("canceled");
        execution.Tags["resilience.attempts"].Should().Be("1");

        capture.Activities.Should().ContainSingle(a =>
            a.Name == "Resilience.Attempt" && a.Tags["resilience.outcome"] == "canceled");
        capture.Measurements.Where(m => m.Name == "resilience.executions")
            .Should().ContainSingle(m => m.Tags["resilience.outcome"] == "canceled");
    }

    /// <summary>GIVEN a typed result WHEN telemetry runs THEN outcome and attempts are recorded without Error tags.</summary>
    [Fact]
    public async Task Telemetry_ShouldRecordTypedResults()
    {
        var policy = new ResiliencePolicyBuilder()
            .WithTelemetry("typed")
            .Retry(maxAttempts: 2, baseDelay: TimeSpan.Zero)
            .Build();
        var calls = 0;
        using var capture = new TelemetryCapture();

        var result = await policy.RunAsync<int, string>(
            _ =>
            {
                calls++;
                return Task.FromResult(calls == 1
                    ? Result<int, string>.Failure("TRANSIENT")
                    : Result<int, string>.Success(4));
            },
            error => error.Code,
            error => error == "TRANSIENT");

        result.IsSuccess.Should().BeTrue();
        calls.Should().Be(2);

        var execution = capture.Activities.Should().ContainSingle(a => a.Name == "Resilience.Execute").Subject;
        execution.Tags["resilience.policy"].Should().Be("typed");
        execution.Tags["resilience.outcome"].Should().Be("success");
        execution.Tags["resilience.attempts"].Should().Be("2");
        execution.Tags.Should().NotContainKey("resilience.error.code");
        capture.Activities.Where(a => a.Name == "Resilience.Attempt").Should().HaveCount(2);
    }

    /// <summary>GIVEN throwing hedge cancellation callbacks THEN they produce a bounded diagnostic event without replacing success.</summary>
    [Fact]
    public async Task Telemetry_HedgeCallbackFailureIsDiagnosticOnly()
    {
        using var capture = new TelemetryCapture();
        var policy = new ResiliencePolicyBuilder().WithTelemetry("hedge-cleanup")
            .Hedge(2, TimeSpan.Zero).Build();
        var winner = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loser = new TaskCompletionSource<Result<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var running = policy.RunAsync<int>(token =>
        {
            if (++calls == 1)
            {
                return winner.Task;
            }

            token.Register(() => throw new InvalidOperationException("secondary callback"));
            return loser.Task;
        }).AsTask();

        try
        {
            winner.SetResult(Result<int>.Success(7));
            (await running.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken))
                .IsSuccess.Should().BeTrue();
            var attempt = capture.Activities.Should().ContainSingle(a => a.Name == "Resilience.Attempt").Subject;
            attempt.Tags["resilience.outcome"].Should().Be("success");
            attempt.Events.Should().ContainSingle().Which.Should().Be("resilience.hedge.cancellation_callback_failed");
        }
        finally
        {
            loser.TrySetResult(Result<int>.Success(1));
        }
    }

    /// <summary>GIVEN a canceled operation returns a result THEN telemetry records cancellation rather than success.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Telemetry_CanceledReturnedResultIsNotSuccess(bool typed)
    {
        using var capture = new TelemetryCapture();
        using var source = new CancellationTokenSource();
        var policy = new ResiliencePolicyBuilder().WithTelemetry("cancel-before-commit").Build();
        if (typed)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ExecuteAsync<int, string>(_ =>
            {
                source.Cancel();
                return Task.FromResult(Result<int, string>.Success(1));
            }, error => error.Code, cancellationToken: source.Token).AsTask());
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => policy.ExecuteAsync<int>(_ =>
            {
                source.Cancel();
                return Task.FromResult(Result<int>.Success(1));
            }, source.Token).AsTask());
        }

        capture.Activities.Should().HaveCount(2).And.OnlyContain(a => a.Tags["resilience.outcome"] == "canceled");
        capture.Measurements.Should().HaveCount(3).And.OnlyContain(m => m.Tags["resilience.outcome"] == "canceled");
    }
}
