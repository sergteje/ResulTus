// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Contracts;
using ResulTus.Validation;

namespace ResulTus.Testing;

/// <summary>Thrown when a contract validation assertion fails.</summary>
public sealed class ContractValidationAssertionException : Exception
{
    /// <summary>Initializes a new exception with the given message.</summary>
    /// <param name="message">The assertion failure message.</param>
    public ContractValidationAssertionException(string message)
        : base(message)
    {
    }
}

/// <summary>Assertions over a contract validation result.</summary>
/// <typeparam name="T">The validated contract type.</typeparam>
public sealed class ContractTestResult<T>
{
    private readonly ValidationErrors? _errors;

    internal ContractTestResult(ValidationErrors? errors) => _errors = errors;

    /// <summary>Gets a value indicating whether validation succeeded.</summary>
    public bool IsValid => _errors is null;

    /// <summary>Gets the validation errors, or <see langword="null"/> when validation succeeded.</summary>
    public ValidationErrors? Errors => _errors;

    /// <summary>Asserts that at least one issue was reported for the selected property path.</summary>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="getter">A member-access selector for the property.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>Assertions over the matched issues.</returns>
    public ContractFieldValidationAssertions ShouldHaveValidationErrorFor<TProperty>(
        Func<T, TProperty> getter,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        return ShouldHaveValidationErrorFor(ContractPropertyPath.Parse(getterExpression));
    }

    /// <summary>Asserts that at least one issue was reported for the given field path.</summary>
    /// <param name="propertyName">The exact reported field path.</param>
    /// <returns>Assertions over the matched issues.</returns>
    public ContractFieldValidationAssertions ShouldHaveValidationErrorFor(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        var matched = FindIssues(propertyName);
        if (matched.Count == 0)
        {
            throw new ContractValidationAssertionException(
                $"Expected a validation error for '{propertyName}', but none was reported.");
        }

        return new ContractFieldValidationAssertions(propertyName, matched);
    }

    /// <summary>Asserts that no issue was reported for the selected property path.</summary>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="getter">A member-access selector for the property.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>This result, for chaining.</returns>
    public ContractTestResult<T> ShouldNotHaveValidationErrorFor<TProperty>(
        Func<T, TProperty> getter,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        string propertyName = ContractPropertyPath.Parse(getterExpression);
        var matched = FindIssues(propertyName);
        if (matched.Count != 0)
        {
            throw new ContractValidationAssertionException(
                $"Expected no validation error for '{propertyName}', but found {matched.Count}.");
        }

        return this;
    }

    /// <summary>Asserts that at least one validation issue was reported.</summary>
    /// <returns>This result, for chaining.</returns>
    public ContractTestResult<T> ShouldHaveAnyValidationError()
    {
        if (_errors is null || _errors.Issues.Count == 0)
        {
            throw new ContractValidationAssertionException("Expected validation errors, but validation succeeded.");
        }

        return this;
    }

    /// <summary>Asserts that validation succeeded with no issues.</summary>
    /// <returns>This result, for chaining.</returns>
    public ContractTestResult<T> ShouldNotHaveAnyValidationError()
    {
        if (_errors is { Issues.Count: > 0 })
        {
            throw new ContractValidationAssertionException(
                $"Expected no validation errors, but found {_errors.Issues.Count}.");
        }

        return this;
    }

    private List<ValidationIssue> FindIssues(string propertyName)
    {
        var matched = new List<ValidationIssue>();
        if (_errors is null)
        {
            return matched;
        }

        foreach (var issue in _errors.Issues)
        {
            if (string.Equals(issue.Field, propertyName, StringComparison.Ordinal))
            {
                matched.Add(issue);
            }
        }

        return matched;
    }
}

/// <summary>Assertions over the issues reported for one field.</summary>
public sealed class ContractFieldValidationAssertions
{
    private readonly string _propertyName;
    private readonly IReadOnlyList<ValidationIssue> _issues;

    internal ContractFieldValidationAssertions(string propertyName, IReadOnlyList<ValidationIssue> issues)
    {
        _propertyName = propertyName;
        _issues = issues;
    }

    /// <summary>Gets the matched issues in reported order.</summary>
    public IReadOnlyList<ValidationIssue> Issues => _issues;

    /// <summary>Asserts that at least one matched issue has the exact message.</summary>
    /// <param name="expectedMessage">The expected failure message.</param>
    /// <returns>This assertions object.</returns>
    public ContractFieldValidationAssertions WithMessage(string expectedMessage)
    {
        ArgumentNullException.ThrowIfNull(expectedMessage);
        foreach (var issue in _issues)
        {
            if (string.Equals(issue.Message, expectedMessage, StringComparison.Ordinal))
            {
                return this;
            }
        }

        throw new ContractValidationAssertionException(
            $"Expected a validation message '{expectedMessage}' for '{_propertyName}'.");
    }

    /// <summary>Asserts that at least one matched issue has the exact code.</summary>
    /// <param name="expectedCode">The expected failure code.</param>
    /// <returns>This assertions object.</returns>
    public ContractFieldValidationAssertions WithErrorCode(string expectedCode)
    {
        ArgumentNullException.ThrowIfNull(expectedCode);
        foreach (var issue in _issues)
        {
            if (string.Equals(issue.Code, expectedCode, StringComparison.Ordinal))
            {
                return this;
            }
        }

        throw new ContractValidationAssertionException(
            $"Expected validation code '{expectedCode}' for '{_propertyName}'.");
    }
}

/// <summary>Testing helpers for contract validators.</summary>
public static class ContractValidationTestingExtensions
{
    /// <summary>Validates an instance and wraps the result for assertions.</summary>
    /// <typeparam name="T">The validated contract type.</typeparam>
    /// <param name="validator">The contract validator.</param>
    /// <param name="instance">The instance to validate.</param>
    /// <returns>The assertion wrapper.</returns>
    public static ContractTestResult<T> TestValidate<T>(this IContractValidator<T> validator, T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = validator.Validate(instance);
        return FromResult(result);
    }

    /// <summary>Validates an instance asynchronously and wraps the result for assertions.</summary>
    /// <typeparam name="T">The validated contract type.</typeparam>
    /// <param name="validator">The asynchronous contract validator.</param>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="cancellationToken">The cancellation token supplied by the caller.</param>
    /// <returns>The assertion wrapper.</returns>
    public static async Task<ContractTestResult<T>> TestValidateAsync<T>(
        this IContractAsyncValidator<T> validator, T instance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
        return FromResult(result);
    }

    private static ContractTestResult<T> FromResult<T>(Result<T, ValidationErrors> result)
    {
        if (!result.TryGetError(out var errors))
        {
            return new ContractTestResult<T>(null);
        }

        if (errors is not { HasErrors: true })
        {
            throw new InvalidOperationException("A failed validation must include at least one issue.");
        }

        return new ContractTestResult<T>(errors);
    }
}
