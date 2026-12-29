// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Validation;

/// <summary>
/// Describes whether an incident prevents validation from succeeding.
/// </summary>
public enum ValidationSeverity
{
    /// <summary>The incident represents a validation failure.</summary>
    Error = 0,

    /// <summary>The incident is advisory and does not by itself cause validation to fail.</summary>
    Warning = 1,

    /// <summary>The incident is informational and does not by itself cause validation to fail.</summary>
    Information = 2,
}
