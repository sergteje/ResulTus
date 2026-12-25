// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Extensions.Tests;

/// <summary>Regression checks for the shared zero-allocation sensor itself.</summary>
public class AllocationProbeTests
{
    private static byte[]? _allocated;

    /// <summary>Warmup and measurement share a fresh worker, not the runner's execution context.</summary>
    [Fact]
    public void Measure_ShouldIsolateThreadAndExecutionContext()
    {
        var caller = Environment.CurrentManagedThreadId;
        var ambient = new AsyncLocal<object?> { Value = new object() };
        var worker = 0;
        var calls = 0;
        var allocated = AllocationProbe.Measure(() =>
        {
            if (worker == 0) worker = Environment.CurrentManagedThreadId;
            if (worker != Environment.CurrentManagedThreadId || ambient.Value is not null)
                throw new InvalidOperationException("The probe inherited or switched execution contexts.");
            return ++calls;
        }, warmups: 4, iterations: 10);

        worker.Should().NotBe(caller);
        calls.Should().Be(14);
        allocated.Should().Be(0);
    }

    /// <summary>A real allocation cannot disappear into the dedicated thread or warmup.</summary>
    [Fact]
    public void Measure_ShouldDetectKnownAllocations()
    {
        AllocationProbe.Measure(static () =>
        {
            _allocated = new byte[64];
            return _allocated.Length;
        }, warmups: 4, iterations: 10).Should().BeGreaterThan(0);
    }

    /// <summary>The original worker exception must be surfaced as a test failure.</summary>
    [Fact]
    public void Measure_ShouldPropagateWorkerException()
    {
        var expected = new InvalidOperationException("probe failure");
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() =>
            AllocationProbe.Measure(() => throw expected, warmups: 1, iterations: 1)));
    }

    /// <summary>An allocation sensor must not await an unfinished task and switch accounting threads.</summary>
    [Theory]
    [InlineData(1)] // warmup
    [InlineData(2)] // measured window
    public void MeasureCompleted_ShouldRejectIncompleteOperation(int incompleteCall)
    {
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var error = Assert.Throws<InvalidOperationException>(() =>
            AllocationProbe.MeasureCompleted(() => ++calls == incompleteCall
                ? new ValueTask<int>(pending.Task) : new ValueTask<int>(1), warmups: 1, iterations: 1));
        error.Message.Should().Contain("synchronous completion");
    }
}
