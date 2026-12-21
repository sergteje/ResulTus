// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Requires a string, array or countable collection property to have at most the given length.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class ContractMaxLengthAttribute : Attribute
{
    /// <summary>Initializes the attribute with the maximum allowed length.</summary>
    /// <param name="length">The maximum number of characters or items; must not be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    public ContractMaxLengthAttribute(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Length = length;
    }

    /// <summary>Gets the maximum allowed length.</summary>
    public int Length { get; }

    /// <summary>Gets or sets the message reported when the value is too long.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.MaxLength</c>.</summary>
    public string? Code { get; set; }
}
