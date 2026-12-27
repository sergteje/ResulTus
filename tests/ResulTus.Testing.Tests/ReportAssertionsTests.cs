// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Testing.Tests;

/// <summary>Exercises assertions for indexed results and validation reports.</summary>
public sealed class ReportAssertionsTests
{
    /// <summary>Preserves indexed typed errors including null.</summary>
    [Fact]
    public void GivenIndexedFailures_WhenAsserting_ThenOriginalErrorAndNullArePreserved()
    {
        IReadOnlyList<Result<int, string?>> rows = new[]
        {
            Result<int, string?>.Success(1),
            Result<int, string?>.Failure("IMPORT_INVALID"),
            Result<int, string?>.Failure(null)
        };
        Assert.Equal("IMPORT_INVALID", rows.ShouldFailAt(1));
        Assert.Null(rows.ShouldFailAt(2));
        Assert.Contains("index 0", Assert.Throws<ResultAssertionException>(() => rows.ShouldFailAt(0)).Message);
        Assert.Contains("index 3", Assert.Throws<ResultAssertionException>(() => rows.ShouldFailAt(3)).Message);
        Assert.Throws<ArgumentNullException>(() => ReportAssertions.ShouldFailAt<int, string>(null!, 0));
    }

    /// <summary>Preserves the shared error for a failed import row.</summary>
    [Fact]
    public async Task GivenImportRows_WhenFinalRowFails_ThenSharedErrorAndIndexArePreserved()
    {
        var failure = Error.Validation("IMPORT_INVALID");
        IReadOnlyList<Result<int>> rows = new[] { Result<int>.Success(1), Result<int>.Failure(failure) };
        Assert.Equal(failure, rows.ShouldFailAt(1));
        Assert.Equal(failure, await Task.FromResult(rows).ShouldFailAtAsync(1));
        Assert.Throws<ResultAssertionException>(() => rows.ShouldFailAt(0));
        Assert.Throws<ResultAssertionException>(() => rows.ShouldFailAt(-1));
        Assert.Throws<ArgumentNullException>(() => ReportAssertions.ShouldFailAt<int>(null!, 0));
    }

    /// <summary>Propagates cancellation from awaited results.</summary>
    [Fact]
    public async Task GivenAwaitedResults_WhenCancelled_ThenCancellationPropagates()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var task = Task.FromCanceled<IReadOnlyList<Result<int, string>>>(source.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.ShouldFailAtAsync(0));
    }

    /// <summary>Retains matching validation incidents in their original order.</summary>
    [Fact]
    public async Task GivenValidationReport_WhenMatchingPathAndCode_ThenDuplicatesAndOrderRemain()
    {
        var first = new ValidationIncident(new ValidationIssue("Rows[2].Sku", "bad", "INVALID"));
        var second = new ValidationIncident(new ValidationIssue("Rows[2].Sku", "missing", "INVALID"), ValidationSeverity.Warning);
        var report = new ValidationReport(new[] { first, second, new ValidationIncident(new ValidationIssue("", "object")) });
        var matched = report.ShouldHaveIncident("Rows[2].Sku", "INVALID");
        Assert.Equal(new[] { first, second }, matched);
        Assert.Single(await Task.FromResult(report).ShouldHaveIncidentAsync("", null));
        Assert.Throws<ContractValidationAssertionException>(() => report.ShouldHaveIncident("rows[2].Sku", "INVALID"));
        Assert.Throws<ContractValidationAssertionException>(() => report.ShouldHaveIncident("Rows[2].Sku", null));
        Assert.Throws<ArgumentNullException>(() => report.ShouldHaveIncident(null!, "INVALID"));
    }

    /// <summary>Propagates null argument and task failures.</summary>
    [Fact]
    public async Task GivenNullArgumentsAndFaultedTasks_WhenAsserting_ThenOriginalErrorsPropagate()
    {
        Assert.Throws<ArgumentNullException>(() => ReportAssertions.ShouldHaveIncident(null!, "", null));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ReportAssertions.ShouldHaveIncidentAsync(null!, "", null));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ReportAssertions.ShouldFailAtAsync<int>((Task<IReadOnlyList<Result<int>>>)null!, 0));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ReportAssertions.ShouldFailAtAsync<int, string>((Task<IReadOnlyList<Result<int, string>>>)null!, 0));
        var faulted = Task.FromException<ValidationReport>(new InvalidOperationException("expected"));
        Assert.Equal("expected", (await Assert.ThrowsAsync<InvalidOperationException>(() => faulted.ShouldHaveIncidentAsync("", null))).Message);
    }

    /// <summary>Returns the typed error from an awaited list.</summary>
    [Fact]
    public async Task GivenAsyncRows_WhenMatching_ThenErrorIsReturned()
    {
        IReadOnlyList<Result<int, string>> rows = new[] { Result<int, string>.Failure("IMPORT_LIMIT") };
        Assert.Equal("IMPORT_LIMIT", await Task.FromResult(rows).ShouldFailAtAsync(0));
    }
}
