// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// The comparison performed by <see cref="ContractCompareAttribute"/> between two properties.
/// </summary>
public enum ContractComparison
{
    /// <summary>The property must equal the other property.</summary>
    Equal,

    /// <summary>The property must differ from the other property.</summary>
    NotEqual,

    /// <summary>The property must be less than the other property.</summary>
    LessThan,

    /// <summary>The property must be less than or equal to the other property.</summary>
    LessThanOrEqual,

    /// <summary>The property must be greater than the other property.</summary>
    GreaterThan,

    /// <summary>The property must be greater than or equal to the other property.</summary>
    GreaterThanOrEqual,
}
