// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;

namespace ResulTus.Validation;

/// <summary>
/// An opt-in, ordered snapshot of validation errors and advisory warnings, including reports with
/// no errors. Unlike <see cref="ValidationErrors"/>, a report can be the outcome of successful validation.
/// </summary>
public sealed class ValidationReport
{
    /// <summary>
    /// Copies the reported incidents, keeping their original order and duplicates.
    /// </summary>
    /// <param name="incidents">The incidents to preserve.</param>
    /// <exception cref="ArgumentNullException"><paramref name="incidents"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// An incident has an undefined severity, a null issue field or a null message.
    /// </exception>
    public ValidationReport(IReadOnlyList<ValidationIncident> incidents)
    {
        ArgumentNullException.ThrowIfNull(incidents);

        var snapshot = new List<ValidationIncident>(incidents.Count);
        foreach (var incident in incidents)
        {
            if (incident.Issue.Field is null || incident.Issue.Message is null)
            {
                throw new ArgumentException("Incident fields and messages must not be null.", nameof(incidents));
            }

            switch (incident.Severity)
            {
                case ValidationSeverity.Error:
                    HasErrors = true;
                    break;
                case ValidationSeverity.Warning:
                    HasWarnings = true;
                    break;
                case ValidationSeverity.Information:
                    HasInformation = true;
                    break;
                default:
                    throw new ArgumentException("Incident severity must be defined.", nameof(incidents));
            }

            snapshot.Add(incident);
        }

        Incidents = snapshot.AsReadOnly();
    }

    /// <summary>Gets the read-only incident snapshot in the order reported.</summary>
    public IReadOnlyList<ValidationIncident> Incidents { get; }

    /// <summary>Gets a value indicating whether any incident represents an error.</summary>
    public bool HasErrors { get; }

    /// <summary>Gets a value indicating whether any incident represents an advisory warning.</summary>
    public bool HasWarnings { get; }

    /// <summary>Gets a value indicating whether any incident is informational.</summary>
    public bool HasInformation { get; }

    /// <summary>
    /// Projects a validation result into a report without changing the original result.
    /// </summary>
    /// <typeparam name="T">The type of the validated value.</typeparam>
    /// <param name="result">The original result.</param>
    /// <param name="severitySelector">Optional explicit classifier for each reported issue; defaults to Error.</param>
    /// <returns>The report of the issues actually evaluated, or an empty report on success.</returns>
    /// <remarks>The selector does not change validation execution, cascade or error semantics.</remarks>
    public static ValidationReport FromResult<T>(
        Result<T, ValidationErrors> result,
        Func<ValidationIssue, ValidationSeverity>? severitySelector = null)
        => result.Match(
            _ => new ValidationReport([]),
            errors =>
            {
                var incidents = new List<ValidationIncident>(errors.Issues.Count);
                foreach (var issue in errors.Issues)
                {
                    incidents.Add(new ValidationIncident(issue, severitySelector?.Invoke(issue) ?? ValidationSeverity.Error));
                }

                return new ValidationReport(incidents);
            });

    /// <summary>
    /// Returns an ordered, read-only snapshot of the incidents for a field or nested field path.
    /// </summary>
    /// <param name="field">The exact field path, or the empty string for object-level incidents.</param>
    /// <param name="includeDescendants">
    /// Include nested paths beginning with the given field followed by a dot or opening bracket.
    /// An empty field always matches object-level incidents only.
    /// </param>
    /// <returns>Matching incidents, including every severity and any duplicate entries.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="field"/> is <c>null</c>.</exception>
    /// <remarks>Field matching uses ordinal, case-sensitive comparisons.</remarks>
    public IReadOnlyList<ValidationIncident> ForField(string field, bool includeDescendants = false)
    {
        ArgumentNullException.ThrowIfNull(field);

        var matches = new List<ValidationIncident>();
        foreach (var incident in Incidents)
        {
            var path = incident.Issue.Field;
            if (string.Equals(path, field, StringComparison.Ordinal)
                || (includeDescendants && field.Length > 0 && path.Length > field.Length
                    && path.StartsWith(field, StringComparison.Ordinal) && path[field.Length] is '.' or '['))
            {
                matches.Add(incident);
            }
        }

        return matches.AsReadOnly();
    }

    /// <summary>
    /// Explicitly projects the errors into the existing typed validation failure contract.
    /// </summary>
    /// <returns>The error issues in their original order, including duplicates.</returns>
    /// <exception cref="InvalidOperationException">The report has no errors.</exception>
    /// <remarks>
    /// Keep the original report when warnings matter. The projection deliberately excludes advisory incidents
    /// and refuses to produce a failure payload from an report without errors.
    /// </remarks>
    public ValidationErrors ToValidationErrors()
    {
        if (!HasErrors)
        {
            throw new InvalidOperationException("The validation report has no errors.");
        }

        var errors = new List<ValidationIssue>();
        foreach (var incident in Incidents)
        {
            if (incident.Severity == ValidationSeverity.Error)
            {
                errors.Add(incident.Issue);
            }
        }

        return new ValidationErrors(errors);
    }
}
