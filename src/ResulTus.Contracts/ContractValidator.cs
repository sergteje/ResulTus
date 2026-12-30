// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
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
    private readonly List<Func<T, bool>> _validatorConditions = [];
    private readonly List<string> _activeRuleSets = [];
    private readonly ContractRuleConfiguration _configuration = new();

    /// <summary>Gets or initializes the default cascade mode within each property chain.</summary>
    protected CascadeMode RuleLevelCascadeMode { get; init; }

    /// <summary>Gets or initializes the cascade mode between property chains.</summary>
    protected CascadeMode ClassLevelCascadeMode { get; init; }

    /// <summary>
    /// Gets or initializes an optional message provider receiving the rule code and message template,
    /// returning a localized template or <see langword="null"/> to keep the original.
    /// </summary>
    protected Func<string, string, string?>? MessageProvider { get; set; }

    internal bool HasAsyncRules
    {
        get
        {
            _configuration.Freeze(_chains);
            foreach (var chain in _chains)
            {
                if (chain.HasAsyncRule)
                {
                    return true;
                }
            }

            return false;
        }
    }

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
        ValidatePropertyName(propertyName);
        var resolved = propertyName ?? ContractPropertyPath.Parse(getterExpression);
        var chain = new ContractRuleBuilder<T, TProperty>(
            _configuration, getter, resolved, [.. _validatorConditions], [.. _activeRuleSets], MessageProvider);
        _configuration.Change(() => _chains.Add(chain));
        return chain;
    }

    /// <summary>Starts a chain of rules for the elements of a collection property.</summary>
    /// <typeparam name="TElement">The collection element type.</typeparam>
    /// <param name="getter">A collection getter, normally a direct member-access lambda.</param>
    /// <param name="propertyName">An explicit field path, required for computed getters.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>The builder for the collection rules and per-element child rules.</returns>
    /// <exception cref="ArgumentException">The getter has no inferable field path or the explicit path is blank.</exception>
    protected ContractCollectionRuleBuilder<T, TElement> RuleForEach<TElement>(
        Func<T, IEnumerable<TElement>?> getter,
        string? propertyName = null,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ValidatePropertyName(propertyName);
        var resolved = propertyName ?? ContractPropertyPath.Parse(getterExpression);
        var chain = new ContractCollectionRuleBuilder<T, TElement>(
            _configuration, getter, resolved, [.. _validatorConditions], [.. _activeRuleSets], MessageProvider);
        _configuration.Change(() => _chains.Add(chain));
        return chain;
    }

    /// <summary>Applies a model condition to every property chain declared inside <paramref name="rules"/>.</summary>
    /// <param name="condition">The condition, evaluated during validation.</param>
    /// <param name="rules">Declares the rules controlled by the condition.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="rules"/> is <see langword="null"/>.</exception>
    protected void When(Func<T, bool> condition, Action rules)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(rules);
        Condition(condition, rules);
    }

    /// <summary>Applies the inverse of a model condition to chains declared inside <paramref name="rules"/>.</summary>
    /// <param name="condition">The condition, evaluated during validation.</param>
    /// <param name="rules">Declares the rules controlled by the condition.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="rules"/> is <see langword="null"/>.</exception>
    protected void Unless(Func<T, bool> condition, Action rules)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(rules);
        Condition(instance => !condition(instance), rules);
    }

    /// <summary>
    /// Declares rules that run only when their rule set is explicitly selected during validation.
    /// </summary>
    /// <param name="ruleSetName">The rule set name.</param>
    /// <param name="rules">Declares the rules that belong to the rule set.</param>
    /// <exception cref="ArgumentException"><paramref name="ruleSetName"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is <see langword="null"/>.</exception>
    protected void RuleSet(string ruleSetName, Action rules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleSetName);
        ArgumentNullException.ThrowIfNull(rules);
        _configuration.Change(() => _activeRuleSets.Add(ruleSetName));
        try
        {
            rules();
        }
        finally
        {
            _configuration.Change(() => _activeRuleSets.RemoveAt(_activeRuleSets.Count - 1));
        }
    }

    private void Condition(Func<T, bool> condition, Action rules)
    {
        _configuration.Change(() => _validatorConditions.Add(condition));
        try
        {
            rules();
        }
        finally
        {
            _configuration.Change(() => _validatorConditions.RemoveAt(_validatorConditions.Count - 1));
        }
    }

    private static void ValidatePropertyName(string? propertyName)
    {
        if (propertyName is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">An asynchronous rule exists; use <see cref="ValidateAsync(T,CancellationToken)"/>.</exception>
    public Result<T, ValidationErrors> Validate(T instance)
        => ValidateCore(instance, [], CancellationToken.None);

    /// <summary>Validates only the chains declared in the selected rule sets.</summary>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="ruleSets">Rule set names to include.</param>
    /// <returns>A successful result carrying the instance, or every collected issue.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> or <paramref name="ruleSets"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A rule set name is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">An asynchronous rule exists; use <see cref="ValidateAsync(T,CancellationToken,string[])"/>.</exception>
    public Result<T, ValidationErrors> Validate(T instance, params string[] ruleSets)
    {
        ValidateRuleSets(ruleSets);
        return ValidateCore(instance, ruleSets, CancellationToken.None);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <see langword="null"/>.</exception>
    public ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken)
        => ValidateAsyncCore(instance, [], cancellationToken);

    /// <summary>Validates asynchronously only the chains declared in the selected rule sets.</summary>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="cancellationToken">The cancellation token supplied by the caller.</param>
    /// <param name="ruleSets">Rule set names to include.</param>
    /// <returns>A successful result carrying the instance, or every collected issue.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> or <paramref name="ruleSets"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A rule set name is empty or whitespace.</exception>
    public ValueTask<Result<T, ValidationErrors>> ValidateAsync(
        T instance, CancellationToken cancellationToken, params string[] ruleSets)
    {
        ValidateRuleSets(ruleSets);
        return ValidateAsyncCore(instance, ruleSets, cancellationToken);
    }

    /// <summary>Validates using caller data and an explicit culture, optionally selecting rule sets.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="context">The context provided for this execution only.</param>
    /// <param name="ruleSets">Rule set names to include; omit to run the default chains.</param>
    /// <returns>A successful result carrying the instance, or every collected issue.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A rule set name is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">An asynchronous rule exists or an evaluated rule expects a different context type.</exception>
    public Result<T, ValidationErrors> ValidateWithContext<TData>(
        T instance, ContractValidationContext<TData> context, params string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(context);
        ValidateRuleSets(ruleSets);
        return ValidateCore(instance, ruleSets, CancellationToken.None, context, context.Culture);
    }

    /// <summary>Validates asynchronously using caller data and an explicit culture, optionally selecting rule sets.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="context">The context provided for this execution only.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <param name="ruleSets">Rule set names to include; omit to run the default chains.</param>
    /// <returns>A successful result carrying the instance, or every collected issue.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A rule set name is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">An evaluated rule expects a different context type.</exception>
    public ValueTask<Result<T, ValidationErrors>> ValidateAsyncWithContext<TData>(
        T instance, ContractValidationContext<TData> context, CancellationToken cancellationToken, params string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(context);
        ValidateRuleSets(ruleSets);
        return ValidateAsyncCore(instance, ruleSets, cancellationToken, context, context.Culture);
    }

    /// <summary>Validates only the explicitly selected fluent field paths in the selected rule sets.</summary>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="propertyPaths">Canonical property paths, including optional collection indexes or wildcards.</param>
    /// <param name="ruleSets">Rule sets to include; omit for default chains.</param>
    /// <returns>The instance on success, or ordered validation issues including unresolved selections.</returns>
    public Result<T, ValidationErrors> ValidateSelected(
        T instance, IReadOnlyList<string> propertyPaths, params string[] ruleSets)
        => ValidateSelectedCore(instance, propertyPaths, ruleSets, CancellationToken.None, synchronous: true)
            .GetAwaiter().GetResult();

    /// <summary>Asynchronously validates only the explicitly selected fluent field paths.</summary>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="propertyPaths">Canonical property paths, including optional collection indexes or wildcards.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <param name="ruleSets">Rule sets to include; omit for default chains.</param>
    /// <returns>The instance on success, or ordered validation issues including unresolved selections.</returns>
    public ValueTask<Result<T, ValidationErrors>> ValidateSelectedAsync(
        T instance, IReadOnlyList<string> propertyPaths, CancellationToken cancellationToken, params string[] ruleSets)
        => ValidateSelectedCore(instance, propertyPaths, ruleSets, cancellationToken, synchronous: false);

    /// <summary>Validates selected fluent paths with per-execution caller data and culture.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="propertyPaths">Canonical property paths, including optional collection indexes or wildcards.</param>
    /// <param name="context">The context provided for this execution only.</param>
    /// <param name="ruleSets">Rule sets to include; omit for default chains.</param>
    /// <returns>The instance on success, or ordered validation issues including unresolved selections.</returns>
    public Result<T, ValidationErrors> ValidateSelectedWithContext<TData>(
        T instance, IReadOnlyList<string> propertyPaths, ContractValidationContext<TData> context, params string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ValidateSelectedCore(instance, propertyPaths, ruleSets, CancellationToken.None,
            synchronous: true, context, context.Culture).GetAwaiter().GetResult();
    }

    /// <summary>Asynchronously validates selected fluent paths with per-execution caller data and culture.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="propertyPaths">Canonical property paths, including optional collection indexes or wildcards.</param>
    /// <param name="context">The context provided for this execution only.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <param name="ruleSets">Rule sets to include; omit for default chains.</param>
    /// <returns>The instance on success, or ordered validation issues including unresolved selections.</returns>
    public ValueTask<Result<T, ValidationErrors>> ValidateSelectedAsyncWithContext<TData>(
        T instance, IReadOnlyList<string> propertyPaths, ContractValidationContext<TData> context,
        CancellationToken cancellationToken, params string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ValidateSelectedCore(instance, propertyPaths, ruleSets, cancellationToken,
            synchronous: false, context, context.Culture);
    }

    private ValueTask<Result<T, ValidationErrors>> ValidateSelectedCore(
        T instance, IReadOnlyList<string> propertyPaths, string[] ruleSets, CancellationToken cancellationToken,
        bool synchronous, object? context = null, CultureInfo? culture = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(instance);
        ValidateRuleSets(ruleSets);
        var selection = new ContractPathSelection(propertyPaths);
        cancellationToken.ThrowIfCancellationRequested();
        if (selection.ParseErrors is { } errors)
        {
            return new(Result<T, ValidationErrors>.Failure(errors));
        }

        return synchronous
            ? new(ValidateCore(instance, ruleSets, cancellationToken, context, culture, selection))
            : ValidateAsyncCore(instance, ruleSets, cancellationToken, context, culture, selection);
    }

    // Each child keeps its own condition cache and default rule-set selection.
    internal Result<T, ValidationErrors> ValidateNested(
        T instance, ContractConditionCache parent, CancellationToken token, string path = "")
        => ValidateCore(instance, [], token, parent.Context, parent.Culture, parent.Selection, parent.SelectionPath(path));

    internal ValueTask<Result<T, ValidationErrors>> ValidateNestedAsync(
        T instance, ContractConditionCache parent, CancellationToken token, string path = "")
        => ValidateAsyncCore(instance, [], token, parent.Context, parent.Culture, parent.Selection, parent.SelectionPath(path));

    private static void ValidateRuleSets(string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(ruleSets);
        foreach (string name in ruleSets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        }
    }

    private Result<T, ValidationErrors> ValidateCore(
        T instance, string[] ruleSets, CancellationToken cancellationToken, object? context = null, CultureInfo? culture = null,
        ContractPathSelection? selection = null, string selectionPrefix = "")
    {
        if (instance is null)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        _configuration.Freeze(_chains);
        foreach (var chain in _chains)
        {
            if (chain.HasAsyncRule)
            {
                throw new InvalidOperationException("This validator has asynchronous rules. Use ValidateAsync instead.");
            }
        }

        // All rule evaluations in this path complete synchronously, including failures.
        return EvaluateAsync(instance, ruleSets, cancellationToken, synchronous: true, context, culture, selection, selectionPrefix)
            .GetAwaiter().GetResult();
    }

    private async ValueTask<Result<T, ValidationErrors>> ValidateAsyncCore(
        T instance, string[] ruleSets, CancellationToken cancellationToken, object? context = null, CultureInfo? culture = null,
        ContractPathSelection? selection = null, string selectionPrefix = "")
    {
        if (instance is null)
        {
            throw new ArgumentNullException(nameof(instance));
        }

        _configuration.Freeze(_chains);
        return await EvaluateAsync(instance, ruleSets, cancellationToken, synchronous: false, context, culture, selection, selectionPrefix)
            .ConfigureAwait(false);
    }

    private async ValueTask<Result<T, ValidationErrors>> EvaluateAsync(
        T instance, string[] ruleSets, CancellationToken cancellationToken, bool synchronous, object? context, CultureInfo? culture,
        ContractPathSelection? selection, string selectionPrefix)
    {
        cancellationToken.ThrowIfCancellationRequested();
        List<ValidationIssue>? issues = null;
        ContractConditionCache conditions = _configuration.HasRuleDependencies
            ? new ContractDependencyConditionCache(synchronous, context, culture, selection, selectionPrefix)
            : new ContractConditionCache(synchronous, context, culture, selection, selectionPrefix);
        foreach (var chain in _chains)
        {
            cancellationToken.ThrowIfCancellationRequested();
            issues = await chain.EvaluateAsync(
                instance, string.Empty, ruleSets, RuleLevelCascadeMode, issues, conditions, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (issues is not null && ClassLevelCascadeMode == CascadeMode.Stop)
            {
                break;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        // Only the root reports unresolved input, and only if ordinary rules did not already fail.
        // Cascade may legitimately stop before a later selected field is visited.
        if (issues is null && selection is not null && selectionPrefix.Length == 0)
        {
            issues = selection.UnresolvedIssues();
        }

        return issues is null
            ? Result<T, ValidationErrors>.Success(instance)
            : Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }
}

internal interface IContractRuleChain<T>
{
    bool HasAsyncRule { get; }

    void ValidateRuleDependencies(HashSet<string> earlier);

    ValueTask<List<ValidationIssue>?> EvaluateAsync(
        T instance, string prefix, string[] ruleSets, CascadeMode defaultCascade, List<ValidationIssue>? issues,
        ContractConditionCache conditions, CancellationToken token);
}
