// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Requires a numeric property to fall within the inclusive range <c>[minimum, maximum]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class ContractRangeAttribute : Attribute
{
    /// <summary>Initializes the attribute with the inclusive bounds.</summary>
    /// <param name="minimum">The inclusive lower bound.</param>
    /// <param name="maximum">The inclusive upper bound.</param>
    /// <exception cref="ArgumentException"><paramref name="minimum"/> is greater than <paramref name="maximum"/>.</exception>
    public ContractRangeAttribute(int minimum, int maximum)
    {
        if (minimum > maximum)
        {
            throw new ArgumentException("The minimum cannot be greater than the maximum.", nameof(minimum));
        }

        Minimum = minimum;
        Maximum = maximum;
    }

    /// <summary>Gets the inclusive lower bound.</summary>
    public int Minimum { get; }

    /// <summary>Gets the inclusive upper bound.</summary>
    public int Maximum { get; }

    /// <summary>Gets or sets the message reported when the value is out of range.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.Range</c>.</summary>
    public string? Code { get; set; }
}
