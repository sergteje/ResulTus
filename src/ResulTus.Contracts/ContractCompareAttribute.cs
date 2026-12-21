// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Requires a property to satisfy a comparison against another property of the same contract.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
public sealed class ContractCompareAttribute : Attribute
{
    /// <summary>Initializes an equality comparison against <paramref name="otherProperty"/>.</summary>
    /// <param name="otherProperty">The name of the other property on the same contract.</param>
    /// <exception cref="ArgumentException"><paramref name="otherProperty"/> is null or whitespace.</exception>
    public ContractCompareAttribute(string otherProperty)
        : this(otherProperty, ContractComparison.Equal)
    {
    }

    /// <summary>Initializes a comparison against <paramref name="otherProperty"/>.</summary>
    /// <param name="otherProperty">The name of the other property on the same contract.</param>
    /// <param name="comparison">The comparison to perform.</param>
    /// <exception cref="ArgumentException"><paramref name="otherProperty"/> is null or whitespace.</exception>
    public ContractCompareAttribute(string otherProperty, ContractComparison comparison)
    {
        if (string.IsNullOrWhiteSpace(otherProperty))
        {
            throw new ArgumentException("The other property name is required.", nameof(otherProperty));
        }

        OtherProperty = otherProperty;
        Comparison = comparison;
    }

    /// <summary>Gets the name of the other property on the same contract.</summary>
    public string OtherProperty { get; }

    /// <summary>Gets the comparison to perform.</summary>
    public ContractComparison Comparison { get; }

    /// <summary>Gets or sets the message reported when the comparison fails.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.Compare</c>.</summary>
    public string? Code { get; set; }
}
