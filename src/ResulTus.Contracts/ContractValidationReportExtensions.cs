// Copyright (c) ResulTus. All rights reserved.

using System;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>Explicitly projects the issues of a completed Contracts validation into a severity report.</summary>
public static class ContractValidationReportExtensions
{
    /// <summary>
    /// Reports evaluated validation issues using an optional caller-provided severity classifier.
    /// </summary>
    /// <typeparam name="T">The type of the validated value.</typeparam>
    /// <param name="result">The original Contracts validation result.</param>
    /// <param name="severitySelector">The explicit classifier; issues default to Error.</param>
    /// <returns>The report, preserving paths, codes, messages, order and duplicates.</returns>
    /// <remarks>
    /// Built-in selection and dependency-unavailable errors always remain blocking.
    /// This projection neither re-evaluates rules nor changes cascade or dependency outcomes.
    /// </remarks>
    public static ValidationReport ToContractValidationReport<T>(
        this Result<T, ValidationErrors> result,
        Func<ValidationIssue, ValidationSeverity>? severitySelector = null)
        => ValidationReport.FromResult(result, issue =>
            issue.Code is "Contract.SelectionInvalid" or "Contract.SelectionNotFound" or "Contract.DependencyUnavailable"
                ? ValidationSeverity.Error
                : severitySelector?.Invoke(issue) ?? ValidationSeverity.Error);
}
