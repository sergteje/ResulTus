// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>Defines reflection-free fluent validation for a contract.</summary>
/// <typeparam name="T">The contract type.</typeparam>
/// <remarks>
/// Configure rules only in the derived constructor. A configured validator can be shared across
/// calls when its getters, conditions and predicates are safe to call concurrently.
/// </remarks>
public abstract class ContractValidator<T> : IContractValidator<T>, IContractAsyncValidator<T>
{
    private readonly List<IContractRuleChain<T>> _chains = [];
    private readonly ContractRuleConfiguration _configuration = new();

    /// <summary>Gets or initializes the default cascade mode within each property chain.</summary>
    protected CascadeMode RuleLevelCascadeMode { get; init; }

    /// <summary>Gets or initializes the cascade mode between property chains.</summary>
    protected CascadeMode ClassLevelCascadeMode { get; init; }

    /// <summary>Starts a chain of rules for the given property getter.</summary>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="getter">A property getter, normally a direct member-access lambda.</param>
    /// <param name="propertyName">An explicit field path, required for computed getters.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>The builder for the new property chain.</returns>
    /// <exception cref="ArgumentException">The getter has no inferable field path or the explicit path is blank.</exception>
    protected ContractRuleBuilder<T, TProperty> RuleFor<TProperty>(
        Func<T, TProperty> getter,
        string? propertyName = null,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        if (propertyName is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        }

        var chain = new ContractRuleBuilder<T, TProperty>(
            _configuration, getter, propertyName ?? ContractPropertyPath.Parse(getterExpression));
        _configuration.Change(() => _chains.Add(chain));
        return chain;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">An asynchronous rule exists; use <see cref="ValidateAsync"/>.</exception>
    public Result<T, ValidationErrors> Validate(T instance)
    {
        if (instance is null)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        _configuration.Freeze();
        foreach (var chain in _chains)
        {
            if (chain.HasAsyncRule)
            {
                throw new InvalidOperationException("This validator has asynchronous rules. Use ValidateAsync instead.");
            }
        }

        // All rule evaluations in this path complete synchronously, including failures.
        return EvaluateAsync(instance, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    public async ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken)
    {
        if (instance is null)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        _configuration.Freeze();
        return await EvaluateAsync(instance, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<Result<T, ValidationErrors>> EvaluateAsync(T instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<ValidationIssue>? issues = null;
        foreach (var chain in _chains)
        {
            issues = await chain.EvaluateAsync(instance, RuleLevelCascadeMode, issues, cancellationToken).ConfigureAwait(false);
            if (issues is not null && ClassLevelCascadeMode == CascadeMode.Stop)
            {
                break;
            }
        }

        return issues is null
            ? Result<T, ValidationErrors>.Success(instance)
            : Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }
}

internal interface IContractRuleChain<T>
{
    bool HasAsyncRule { get; }

    ValueTask<List<ValidationIssue>?> EvaluateAsync(
        T instance, CascadeMode defaultCascade, List<ValidationIssue>? issues, CancellationToken token);
}
