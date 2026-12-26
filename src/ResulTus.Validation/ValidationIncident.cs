// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Validation;

/// <summary>
/// An opt-in validation issue carrying an explicit severity.
/// </summary>
/// <param name="Issue">The original validation field/path, message and optional code.</param>
/// <param name="Severity">Whether the issue is a failure or an advisory warning. Defaults to an error.</param>
/// <remarks>
/// The existing <see cref="ValidationIssue"/> and <see cref="ValidationErrors"/> contracts remain
/// unchanged. Combine incidents in a <see cref="ValidationReport"/> when warnings must be retained.
/// </remarks>
public readonly record struct ValidationIncident(ValidationIssue Issue, ValidationSeverity Severity = ValidationSeverity.Error);
