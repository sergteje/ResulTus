// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Testing;

/// <summary>Framework-independent assertions for indexed outcomes and validation reports.</summary>
public static class ReportAssertions
{
    /// <summary>Returns the original shared error at an expected failed index.</summary>
    /// <typeparam name="T">The success type.</typeparam>
    /// <param name="results">Ordered results; index zero identifies the first item.</param>
    /// <param name="index">The expected failure index.</param>
    /// <returns>The original error.</returns>
    public static Error ShouldFailAt<T>(this IReadOnlyList<Result<T>> results, int index)
    {
        ArgumentNullException.ThrowIfNull(results);
        if ((uint)index >= (uint)results.Count)
            throw new ResultAssertionException($"Expected a failure at index {index}, but the report has {results.Count} results.");
        if (!results[index].TryGetValue(out _, out var error))
            return error;
        throw new ResultAssertionException($"Expected a failure at index {index}, but it succeeded.");
    }

    /// <summary>Awaits ordered results and returns the original shared error at an expected failed index.</summary>
    /// <typeparam name="T">The success type.</typeparam>
    /// <param name="resultsTask">A task producing the ordered results.</param>
    /// <param name="index">The expected failure index.</param>
    /// <returns>The original error.</returns>
    public static async Task<Error> ShouldFailAtAsync<T>(this Task<IReadOnlyList<Result<T>>> resultsTask, int index)
    {
        ArgumentNullException.ThrowIfNull(resultsTask);
        return (await resultsTask.ConfigureAwait(false)).ShouldFailAt(index);
    }

    /// <summary>Returns the original typed error at an expected failed index.</summary>
    /// <typeparam name="TSuccess">The success type.</typeparam>
    /// <typeparam name="TError">The error type.</typeparam>
    /// <param name="results">Ordered results; index zero identifies the first item.</param>
    /// <param name="index">The expected failure index.</param>
    /// <returns>The original typed error, including null.</returns>
    public static TError? ShouldFailAt<TSuccess, TError>(this IReadOnlyList<Result<TSuccess, TError>> results, int index)
    {
        ArgumentNullException.ThrowIfNull(results);
        if ((uint)index >= (uint)results.Count)
            throw new ResultAssertionException($"Expected a failure at index {index}, but the report has {results.Count} results.");
        if (!results[index].TryGetError(out var error))
            throw new ResultAssertionException($"Expected a failure at index {index}, but it succeeded.");
        return error;
    }

    /// <summary>Awaits ordered results and returns the original typed error at an expected failed index.</summary>
    /// <typeparam name="TSuccess">The success type.</typeparam>
    /// <typeparam name="TError">The error type.</typeparam>
    /// <param name="resultsTask">A task producing the ordered results.</param>
    /// <param name="index">The expected failure index.</param>
    /// <returns>The original typed error, including null.</returns>
    public static async Task<TError?> ShouldFailAtAsync<TSuccess, TError>(
        this Task<IReadOnlyList<Result<TSuccess, TError>>> resultsTask, int index)
    {
        ArgumentNullException.ThrowIfNull(resultsTask);
        return (await resultsTask.ConfigureAwait(false)).ShouldFailAt(index);
    }

    /// <summary>Returns incidents matching an exact field path and code, retaining order and duplicates.</summary>
    /// <param name="report">The validation report.</param>
    /// <param name="field">The exact field path, including an empty object-level path.</param>
    /// <param name="code">The exact code, including null for an unspecified code.</param>
    /// <returns>A read-only snapshot of matching incidents.</returns>
    public static IReadOnlyList<ValidationIncident> ShouldHaveIncident(
        this ValidationReport report, string field, string? code)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(field);
        var matches = new List<ValidationIncident>();
        foreach (var incident in report.Incidents)
        {
            if (string.Equals(incident.Issue.Field, field, StringComparison.Ordinal)
                && string.Equals(incident.Issue.Code, code, StringComparison.Ordinal))
                matches.Add(incident);
        }

        if (matches.Count == 0)
            throw new ContractValidationAssertionException(
                $"Expected a validation incident for '{field}' with code '{code ?? "<null>"}'.");
        return matches.AsReadOnly();
    }

    /// <summary>Awaits a report and returns incidents matching an exact field path and code.</summary>
    /// <param name="reportTask">A task producing the validation report.</param>
    /// <param name="field">The exact field path.</param>
    /// <param name="code">The exact code, including null.</param>
    /// <returns>A read-only snapshot of matching incidents.</returns>
    public static async Task<IReadOnlyList<ValidationIncident>> ShouldHaveIncidentAsync(
        this Task<ValidationReport> reportTask, string field, string? code)
    {
        ArgumentNullException.ThrowIfNull(reportTask);
        return (await reportTask.ConfigureAwait(false)).ShouldHaveIncident(field, code);
    }
}
