// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Analyzers.Tests;

/// <summary>Regression coverage for assertions that have already checked a unit result.</summary>
public sealed class TestingAssertionAnalyzerTests
{
    /// <summary>Official assertions do not discard an unchecked outcome.</summary>
    [Theory]
    [InlineData("Result.Success().ShouldSucceed();")]
    [InlineData("(await Task.FromResult(Result.Success())).ShouldSucceed();")]
    [InlineData("ResultAssertions.ShouldSucceed(Result.Success());")]
    [InlineData("Result<int>.Success(1).ShouldSucceed();")]
    [InlineData("Result<int, string>.Success(1).ShouldSucceed();")]
    public async Task CheckedUnitResultIsNotIgnored(string statement)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new IgnoredResultAnalyzer(), Source(statement));
        Assert.Empty(diagnostics);
    }

    /// <summary>Awaiting an official unit assertion checks success.</summary>
    [Theory]
    [InlineData("await Task.FromResult(Result.Success()).ShouldSucceedAsync();")]
    [InlineData("await new ValueTask<Result>(Result.Success()).ShouldSucceedAsync();")]
    [InlineData("await Task.FromResult(Result<int>.Success(1)).ShouldSucceedAsync();")]
    [InlineData("await Task.FromResult(Result<int, string>.Success(1)).ShouldSucceedAsync();")]
    public async Task CheckedAsyncUnitResultIsNotDiscarded(string statement)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new DiscardedAwaitAnalyzer(), Source(statement));
        Assert.Empty(diagnostics);
    }

    /// <summary>Dropping an unchecked result remains a warning, including nested payloads.</summary>
    [Theory]
    [InlineData("Result.Success();")]
    [InlineData("Result<Result>.Success(Result.Success()).ShouldSucceed();")]
    [InlineData("Lookalike.ShouldSucceed(Result.Success());")]
    [InlineData("Result<int, Result>.Failure(Result.Success()).ShouldFail();")]
    public async Task UncheckedUnitResultIsStillIgnored(string statement)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new IgnoredResultAnalyzer(), Source(statement));
        Assert.Equal("RESULT001", Assert.Single(diagnostics).Id);
    }

    /// <summary>An awaited nested result or unasserted result still needs checking.</summary>
    [Theory]
    [InlineData("await Task.FromResult(Result.Success());")]
    [InlineData("await Task.FromResult(Result<Result>.Success(Result.Success())).ShouldSucceedAsync();")]
    [InlineData("await Lookalike.ShouldSucceedAsync(Result.Success());")]
    public async Task UncheckedAwaitedResultIsStillDiscarded(string statement)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new DiscardedAwaitAnalyzer(), Source(statement));
        Assert.Equal("RESULT008", Assert.Single(diagnostics).Id);
    }

    /// <summary>The assertion itself must be awaited.</summary>
    [Fact]
    public async Task UnawaitedAssertionStillReports()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new UnawaitedResultAnalyzer(),
            Source("Task.FromResult(Result.Success()).ShouldSucceedAsync();"));
        Assert.Equal("RESULT007", Assert.Single(diagnostics).Id);
    }

    private static string Source(string statement) => $$"""
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Testing;

        static class Lookalike
        {
            public static Result ShouldSucceed(Result result) => result;
            public static Task<Result> ShouldSucceedAsync(Result result) => Task.FromResult(result);
        }

        static class Consumer
        {
            public static async Task Run()
            {
                {{statement}}
            }
        }
        """;
}
