// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Requires a property to carry a value: not null, and for strings not empty or whitespace-only.
/// </summary>
/// <remarks>
/// A collection is only checked for null; combine it with <see cref="ContractMinLengthAttribute"/>
/// to reject an empty collection.
/// </remarks>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class ContractRequiredAttribute : Attribute
{
    /// <summary>Gets or sets the message reported when the value is missing.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.Required</c>.</summary>
    public string? Code { get; set; }
}
