// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Collections.Tests;

/// <summary>Acceptance tests for collecting traversal, including ordering and cancellation.</summary>
public class TraversalReportTests
{
    /// <summary>GIVEN a mixed single-pass source, WHEN traversed, THEN preserve every indexed result and null error.</summary>
    [Fact]
    public void TraverseAll_MixedSinglePass_PreservesIndicesAndNullErrors()
    {
        var calls = 0;
        var enumerations = 0;
        var disposed = false;
        IEnumerable<int> Source()
        {
            enumerations++;
            try { yield return 2; yield return 0; yield return 2; }
            finally { disposed = true; }
        }

        var report = Source().TraverseAll(value =>
        {
            calls++;
            return value == 0 ? Result<int, string?>.Failure(null) : Result<int, string?>.Success(value);
        });

        Assert.Equal(3, calls);
        Assert.Equal(1, enumerations);
        Assert.True(disposed);
        Assert.Equal(3, report.ProcessedCount);
        Assert.Equal(2, report.SuccessCount);
        Assert.Equal(1, report.FailureCount);
        Assert.True(report.Results[0].TryGetValue(out var first));
        Assert.Equal(2, first);
        Assert.True(report.Results[1].TryGetError(out var error));
        Assert.Null(error);
        Assert.Equal(report.Results[0], report.Results[2]);
        Assert.Throws<NotSupportedException>(() =>
        {
            ((IList<Result<int, string?>>)report.Results)[0] = default;
        });
    }

    /// <summary>GIVEN empty and all-failed sources, WHEN traversed, THEN report distinct counts.</summary>
    [Fact]
    public void TraverseAll_EmptyAndAllFailures_DistinguishCounts()
    {
        var empty = Array.Empty<int>().TraverseAll(static value => Result<int, string>.Success(value));
        Assert.Empty(empty.Results);
        Assert.Equal(0, empty.SuccessCount);
        Assert.Equal(0, empty.FailureCount);
        var failures = new[] { 1, 2 }.TraverseAll(static _ => Result<int, string>.Failure("invalid"));
        Assert.Equal(0, failures.SuccessCount);
        Assert.Equal(2, failures.FailureCount);
    }

    /// <summary>GIVEN a value-tier failure, WHEN traversed, THEN preserve the shared error.</summary>
    [Fact]
    public void TraverseAll_ValueTier_PreservesError()
    {
        var error = Error.Validation("BAD_ROW");
        var report = new[] { 0, 1 }.TraverseAll(value => value == 0
            ? Result<int>.Failure(error) : Result<int>.Success(value));
        Assert.Equal(1, report.SuccessCount);
        Assert.True(report.Results[0].TryGetError(out var actual));
        Assert.Equal(error, actual);
    }

    /// <summary>GIVEN a throwing selector, WHEN traversed, THEN propagate and dispose the source.</summary>
    [Fact]
    public void TraverseAll_SelectorThrows_DisposesAndPropagates()
    {
        var disposed = false;
        IEnumerable<int> Source()
        {
            try { yield return 1; }
            finally { disposed = true; }
        }
        Assert.Throws<InvalidOperationException>(() => Source().TraverseAll<int, int, string>(
            static _ => throw new InvalidOperationException()));
        Assert.True(disposed);
    }

    /// <summary>GIVEN a mixed async source, WHEN traversed, THEN preserve source order and counts.</summary>
    [Fact]
    public async Task TraverseAllAsync_Mixed_PreservesOrder()
    {
        var report = await Stream().TraverseAllAsync(static (value, _) => Task.FromResult(
            value == 0 ? Result<int, string>.Failure("invalid") : Result<int, string>.Success(value)));
        Assert.Equal(3, report.ProcessedCount);
        Assert.Equal(2, report.SuccessCount);
        Assert.True(report.Results[1].TryGetError(out var error));
        Assert.Equal("invalid", error);
    }

    /// <summary>GIVEN a value-tier async selector, WHEN traversed, THEN retain its failure.</summary>
    [Fact]
    public async Task TraverseAllAsync_ValueTier_PreservesFailure()
    {
        var report = await Stream().TraverseAllAsync(static (value, _) => Task.FromResult(
            value == 0 ? Result<int>.Failure(Error.Validation("BAD_ROW")) : Result<int>.Success(value)));
        Assert.Equal(1, report.FailureCount);
        Assert.True(report.Results[1].TryGetError(out _));
    }

    /// <summary>GIVEN cancellation during selection, WHEN observed, THEN stop and dispose the source.</summary>
    [Fact]
    public async Task TraverseAllAsync_CancellationAfterSelector_StopsAndDisposes()
    {
        using var cts = new CancellationTokenSource();
        var disposed = false;
        var calls = 0;
        async IAsyncEnumerable<int> Source()
        {
            try
            {
                await Task.CompletedTask;
                yield return 1;
                yield return 2;
            }
            finally { disposed = true; }
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().TraverseAllAsync((value, _) =>
        {
            calls++;
            cts.Cancel();
            return Task.FromResult(Result<int, string>.Success(value));
        }, cts.Token));
        Assert.Equal(1, calls);
        Assert.True(disposed);
    }

    /// <summary>GIVEN a cancelled token, WHEN called, THEN cancel before enumeration.</summary>
    [Fact]
    public async Task TraverseAllAsync_PreCancelled_DoesNotEnumerate()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Stream().TraverseAllAsync(
            static (value, _) => Task.FromResult(Result<int, string>.Success(value)), cts.Token));
    }

    /// <summary>GIVEN null arguments, WHEN traversed, THEN reject them.</summary>
    [Fact]
    public void TraverseAll_NullArguments_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ResultTraversalExtensions.TraverseAll<int, int, string>(
            null!, static value => Result<int, string>.Success(value)));
        Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TraverseAll<int, int, string>(null!));
        Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TraverseAll<int, int>(null!));
    }

    /// <summary>GIVEN null async arguments, WHEN traversed, THEN reject them.</summary>
    [Fact]
    public async Task TraverseAllAsync_NullArguments_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => ResultTraversalExtensions.TraverseAllAsync<int, int, string>(
            null!, static (value, _) => Task.FromResult(Result<int, string>.Success(value))));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Stream().TraverseAllAsync<int, int, string>(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Stream().TraverseAllAsync<int, int>(null!));
    }

    /// <summary>GIVEN cancellation during the final move, WHEN observed, THEN propagate cancellation.</summary>
    [Fact]
    public async Task TraverseAllAsync_CancellationDuringFinalMove_Propagates()
    {
        using var cts = new CancellationTokenSource();
        async IAsyncEnumerable<int> Source()
        {
            await Task.CompletedTask;
            yield return 1;
            cts.Cancel();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().TraverseAllAsync(
            static (value, _) => Task.FromResult(Result<int, string>.Success(value)), cts.Token));
    }

    /// <summary>GIVEN default and null success outcomes, WHEN traversed, THEN retain their original states.</summary>
    [Fact]
    public void TraverseAll_ValueTier_DefaultAndNullSuccess_Preserved()
    {
        Result<string?>[] inputs = [default, Result<string?>.Success(null)];
        var report = inputs.TraverseAll(static result => result);
        Assert.True(report.Results[0].TryGetError(out var error));
        Assert.True(inputs[0].TryGetError(out var expected));
        Assert.Equal(expected, error);
        Assert.True(report.Results[1].TryGetValue(out var value));
        Assert.Null(value);
    }

    /// <summary>GIVEN a faulting async selector, WHEN called, THEN the source is disposed and the exception propagates.</summary>
    [Fact]
    public async Task TraverseAllAsync_SelectorFaults_Disposes()
    {
        var disposed = false;
        async IAsyncEnumerable<int> Source()
        {
            try
            {
                await Task.CompletedTask;
                yield return 1;
            }
            finally { disposed = true; }
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Source().TraverseAllAsync<int, int, string>(
            static (_, _) => Task.FromException<Result<int, string>>(new InvalidOperationException())));
        Assert.True(disposed);
    }

    /// <summary>GIVEN a caller token, WHEN traversed, THEN both source and selector observe it.</summary>
    [Fact]
    public async Task TraverseAllAsync_ForwardsToken()
    {
        using var cts = new CancellationTokenSource();
        async IAsyncEnumerable<int> Source(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token = default)
        {
            Assert.Equal(cts.Token, token);
            await Task.CompletedTask;
            yield return 1;
        }

        var report = await Source().TraverseAllAsync((value, token) =>
        {
            Assert.Equal(cts.Token, token);
            return Task.FromResult(Result<int, string>.Success(value));
        }, cts.Token);
        Assert.Equal(1, report.SuccessCount);
    }

    private static async IAsyncEnumerable<int> Stream()
    {
        await Task.CompletedTask;
        yield return 2;
        yield return 0;
        yield return 2;
    }
}
