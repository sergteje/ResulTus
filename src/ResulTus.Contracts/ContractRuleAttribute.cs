// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>
/// Validates a property with a custom <see cref="IContractRule{T}"/> implementation.
/// </summary>
/// <remarks>
/// The rule type is instantiated once per generated validator through its parameterless
/// constructor, with no reflection at validation time.
/// </remarks>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
public sealed class ContractRuleAttribute : Attribute
{
    /// <summary>Initializes the attribute with the rule type.</summary>
    /// <param name="ruleType">The rule type implementing <see cref="IContractRule{T}"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ruleType"/> is <c>null</c>.</exception>
    public ContractRuleAttribute(Type ruleType)
    {
        ArgumentNullException.ThrowIfNull(ruleType);
        RuleType = ruleType;
    }

    /// <summary>Gets the rule type implementing <see cref="IContractRule{T}"/>.</summary>
    public Type RuleType { get; }

    /// <summary>Gets or sets the fallback message used when the rule reports none.</summary>
    public string? Message { get; set; }

    /// <summary>Gets or sets the machine-readable issue code; defaults to <c>Contract.Rule</c>.</summary>
    public string? Code { get; set; }
}
