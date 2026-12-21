// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Requires a string, array or countable collection property to have at least the given length.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class ContractMinLengthAttribute : Attribute
{
    /// <summary>Initializes the attribute with the minimum allowed length.</summary>
    /// <param name="length">The minimum number of characters or items; must not be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    public ContractMinLengthAttribute(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Length = length;
    }

    /// <summary>Gets the minimum allowed length.</summary>
    public int Length { get; }

    /// <summary>Gets or sets the message reported when the value is too short.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.MinLength</c>.</summary>
    public string? Code { get; set; }
}
