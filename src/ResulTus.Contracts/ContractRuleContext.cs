// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>Reports failures from a custom validation rule.</summary>
/// <typeparam name="T">The contract type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public sealed class ContractRuleContext<T, TProperty>
{
    private readonly T _instance;
    private readonly TProperty _value;
    private readonly string _prefix;
    private readonly string _propertyPath;
    private readonly string _defaultCode;
    private List<ValidationIssue>? _failures;

    internal ContractRuleContext(T instance, TProperty value, string prefix, string propertyPath, string defaultCode)
    {
        _instance = instance;
        _value = value;
        _prefix = prefix;
        _propertyPath = propertyPath;
        _defaultCode = defaultCode;
    }

    /// <summary>Gets the contract instance being validated.</summary>
    public T Instance => _instance;

    /// <summary>Gets the property value being validated.</summary>
    public TProperty Value => _value;

    /// <summary>Gets the full field path of the property being validated.</summary>
    public string PropertyName => _propertyPath;

    /// <summary>Adds one failure at the property path or at an explicit relative field path.</summary>
    /// <param name="message">The failure message.</param>
    /// <param name="errorCode">The failure code, or <c>null</c> for the default custom rule code.</param>
    /// <param name="propertyName">A relative field path, or <c>null</c> for the current property.</param>
    /// <exception cref="ArgumentException">A string argument is empty or whitespace.</exception>
    public void AddFailure(string message, string? errorCode = null, string? propertyName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (errorCode is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        }

        if (propertyName is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        }

        string field = propertyName is null ? _propertyPath : ContractPropertyPath.Combine(_prefix, propertyName);
        _failures ??= [];
        _failures.Add(new ValidationIssue(field, message, errorCode ?? _defaultCode));
    }

    internal List<ValidationIssue>? TakeFailures() => _failures;
}
