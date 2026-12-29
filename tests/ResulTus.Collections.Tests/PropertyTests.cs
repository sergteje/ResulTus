// Copyright (c) ResulTus. All rights reserved.

using CsCheck;
using ResulTus.TestInfrastructure;

namespace ResulTus.Collections.Tests;

/// <summary>Generated order, short-circuit and count invariants over bounded duplicate-rich arrays.</summary>
public class PropertyTests
{
    /// <summary>GIVEN a bounded array WHEN combining a lazy stream THEN the first failure wins and enumeration stops there.</summary>
    [Fact]
    public void Combine_PreservesFirstFailureAndOrder()
    {
        PropertyChecks.Run(Gen.Int[-2, 2].Array[0, 16], values =>
        {
            var visited = new List<int>();
            IEnumerable<Result> Source()
            {
                for (var index = 0; index < values.Length; index++)
                {
                    visited.Add(values[index]);
                    yield return values[index] < 0
                        ? Result.Failure(Error.Validation($"index-{index}"))
                        : Result.Success();
                }
            }

            var firstFailure = Array.FindIndex(values, static x => x < 0);
            var expected = firstFailure < 0 ? Result.Success() : Result.Failure(Error.Validation($"index-{firstFailure}"));
            Assert.Equal(expected, Source().Combine());
            Assert.Equal(values.Take(firstFailure < 0 ? values.Length : firstFailure + 1), visited);
        }, static values => $"[{string.Join(",", values)}]");
    }

    /// <summary>GIVEN duplicate-rich arrays WHEN traversing THEN every original index, state, payload and count is preserved.</summary>
    [Fact]
    public void TraverseAll_PreservesIndicesAndCounts()
    {
        PropertyChecks.Run(Gen.Int[-2, 2].Array[0, 16], values =>
        {
            var visited = new List<int>();
            var report = values.TraverseAll(value =>
            {
                visited.Add(value);
                return value < 0 ? Result<int, string?>.Failure(value == -1 ? null : "negative")
                    : Result<int, string?>.Success(value * 2);
            });
            Assert.Equal(values, visited);
            Assert.Equal(values.Length, report.ProcessedCount);
            Assert.Equal(values.Count(static value => value >= 0), report.SuccessCount);
            Assert.Equal(values.Count(static value => value < 0), report.FailureCount);
            Assert.Equal(values.Length, report.Results.Count);
            for (var index = 0; index < values.Length; index++)
            {
                var value = values[index];
                var actual = report.Results[index];
                Assert.Equal(value >= 0, actual.IsSuccess);
                if (value >= 0)
                {
                    Assert.True(actual.TryGetValue(out var payload));
                    Assert.Equal(value * 2, payload);
                }
                else
                {
                    Assert.True(actual.TryGetError(out var error));
                    Assert.Equal(value == -1 ? null : "negative", error);
                }
            }
        }, static values => $"[{string.Join(",", values)}]");
    }

    /// <summary>GIVEN a cancelled token WHEN traversal starts THEN cancellation is distinct from an ordinary typed failure.</summary>
    [Fact]
    public async Task TraverseAllAsync_CancellationIsNotAResult()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var enumerated = false;
        async IAsyncEnumerable<int> Source()
        {
            enumerated = true;
            await Task.CompletedTask;
            yield return 1;
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Source().TraverseAllAsync(
            static (_, _) => Task.FromResult(Result<int, string?>.Failure(null)), cts.Token));
        Assert.False(enumerated);
    }
}
