// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>Configures collection-level rules and per-element child rules for a collection property.</summary>
/// <typeparam name="T">The contract type.</typeparam>
/// <typeparam name="TElement">The collection element type.</typeparam>
public sealed class ContractCollectionRuleBuilder<T, TElement> : IContractRuleChain<T>
{
    private readonly ContractRuleBuilder<T, IEnumerable<TElement>?> _rules;

    internal ContractCollectionRuleBuilder(
        ContractRuleConfiguration configuration,
        Func<T, IEnumerable<TElement>?> getter,
        string propertyName,
        Func<T, bool>[] validatorConditions,
        string[] ruleSets,
        Func<string, string, string?>? messageProvider = null)
        => _rules = new ContractRuleBuilder<T, IEnumerable<TElement>?>(
            configuration, getter, propertyName, validatorConditions, ruleSets, messageProvider);

    bool IContractRuleChain<T>.HasAsyncRule => ((IContractRuleChain<T>)_rules).HasAsyncRule;

    void IContractRuleChain<T>.ValidateRuleDependencies(HashSet<string> earlier)
        => ((IContractRuleChain<T>)_rules).ValidateRuleDependencies(earlier);

    /// <summary>Rejects a null collection. Default message: <c>'{PropertyName}' must not be null.</c></summary>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> NotNull()
    {
        _rules.NotNull();
        return this;
    }

    /// <summary>Rejects an empty collection. Default message: <c>'{PropertyName}' must not be empty.</c></summary>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> NotEmpty()
    {
        _rules.NotEmpty();
        return this;
    }

    /// <summary>Checks that the collection length lies within inclusive bounds.</summary>
    /// <param name="min">The minimum length.</param>
    /// <param name="max">The maximum length.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> Length(int min, int max)
    {
        _rules.Length(min, max);
        return this;
    }

    /// <summary>Checks that the collection length is at least the given value.</summary>
    /// <param name="min">The minimum length.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> MinimumLength(int min)
    {
        _rules.MinimumLength(min);
        return this;
    }

    /// <summary>Checks that the collection length is at most the given value.</summary>
    /// <param name="max">The maximum length.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> MaximumLength(int max)
    {
        _rules.MaximumLength(max);
        return this;
    }

    /// <summary>Checks the collection with a predicate.</summary>
    /// <param name="predicate">A predicate that returns true for a valid collection.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> Must(Func<IEnumerable<TElement>?, bool> predicate)
    {
        _rules.Must(predicate);
        return this;
    }

    /// <summary>Checks the collection with a model-aware predicate.</summary>
    /// <param name="predicate">A predicate that receives the model and collection.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> Must(Func<T, IEnumerable<TElement>?, bool> predicate)
    {
        _rules.Must(predicate);
        return this;
    }

    /// <summary>Checks the collection asynchronously.</summary>
    /// <param name="predicate">An asynchronous predicate receiving the validation cancellation token.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> MustAsync(
        Func<IEnumerable<TElement>?, CancellationToken, ValueTask<bool>> predicate)
    {
        _rules.MustAsync(predicate);
        return this;
    }

    /// <summary>Runs the preceding rule only when the model condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> When(Func<T, bool> condition)
    {
        _rules.When(condition);
        return this;
    }

    /// <summary>Runs the preceding rule only when the model and collection condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> When(Func<T, IEnumerable<TElement>?, bool> condition)
    {
        _rules.When(condition);
        return this;
    }

    /// <summary>Runs the preceding rule only when the model condition does not hold.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> Unless(Func<T, bool> condition)
    {
        _rules.Unless(condition);
        return this;
    }

    /// <summary>Sets the cascade mode for this collection chain.</summary>
    /// <param name="mode">Whether to continue or stop after the first failed rule.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> Cascade(CascadeMode mode)
    {
        _rules.Cascade(mode);
        return this;
    }

    /// <summary>Replaces the field path reported by every rule in this chain.</summary>
    /// <param name="propertyName">The replacement path.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> OverridePropertyName(string propertyName)
    {
        _rules.OverridePropertyName(propertyName);
        return this;
    }

    /// <summary>Replaces the failure message for the preceding rule with a template.</summary>
    /// <param name="message">The template.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> WithMessage(string message)
    {
        _rules.WithMessage(message);
        return this;
    }

    /// <summary>Replaces the error code for the preceding rule.</summary>
    /// <param name="errorCode">The custom machine-readable code.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> WithErrorCode(string errorCode)
    {
        _rules.WithErrorCode(errorCode);
        return this;
    }

    /// <summary>Assigns a validator-local ordinal identity to the preceding collection rule.</summary>
    /// <param name="id">A nonempty identity, unique within this configured validator.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> WithRuleId(string id)
    {
        _rules.WithRuleId(id);
        return this;
    }

    /// <summary>Requires earlier named rules in this validator to have passed in the current execution.</summary>
    /// <param name="prerequisites">One or more ordinal identities of earlier rules in execution order.</param>
    /// <returns>This builder.</returns>
    public ContractCollectionRuleBuilder<T, TElement> DependsOn(params string[] prerequisites)
    {
        _rules.DependsOn(prerequisites);
        return this;
    }

    /// <summary>
    /// Declares inline rules evaluated for every non-null element in ascending index order.
    /// </summary>
    /// <param name="rules">Configures the element rules.</param>
    /// <returns>This builder.</returns>
    /// <remarks>Field paths are produced as <c>Collection[0].Property</c>.</remarks>
    public ContractCollectionRuleBuilder<T, TElement> ChildRules(Action<ContractChildRuleBuilder<TElement>> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var child = new ContractChildRuleBuilder<TElement>();
        child.UseMessageProvider(_rules.MessageProvider);
        rules(child);
        bool asyncRule = child.HasAsyncRules;
        _rules.AddElementRule("ChildRules", asyncRule,
            asyncRule
                ? (collection, path, conditions, token) => ValidateElementsAsync(child, collection, path, conditions, token)
                : (collection, path, conditions, token) => new(ValidateElements(child, collection, path, conditions, token)));
        return this;
    }

    ValueTask<List<ValidationIssue>?> IContractRuleChain<T>.EvaluateAsync(
        T instance, string prefix, string[] ruleSets, CascadeMode defaultCascade, List<ValidationIssue>? issues,
        ContractConditionCache conditions, CancellationToken token)
        => ((IContractRuleChain<T>)_rules).EvaluateAsync(
            instance, prefix, ruleSets, defaultCascade, issues, conditions, token);

    private static List<ValidationIssue>? ValidateElements(
        ContractChildRuleBuilder<TElement> child, IEnumerable<TElement>? collection, string path,
        ContractConditionCache conditions, CancellationToken token)
    {
        if (collection is null)
        {
            return null;
        }

        List<ValidationIssue>? issues = null;
        int index = 0;
        foreach (TElement element in collection)
        {
            token.ThrowIfCancellationRequested();
            if (element is not null)
            {
                string elementPath = ElementPath(path, index);
                if (conditions.Selection is null
                    || conditions.Selection.Match(conditions.SelectionPath(elementPath)) != ContractSelectionMatch.None)
                {
                    var result = child.ValidateNested(element, conditions, token, elementPath);
                    AppendIssues(ref issues, result, elementPath);
                }
            }

            index++;
        }

        return issues;
    }

    private static async ValueTask<List<ValidationIssue>?> ValidateElementsAsync(
        ContractChildRuleBuilder<TElement> child, IEnumerable<TElement>? collection, string path,
        ContractConditionCache conditions, CancellationToken token)
    {
        if (collection is null)
        {
            return null;
        }

        List<ValidationIssue>? issues = null;
        int index = 0;
        foreach (TElement element in collection)
        {
            token.ThrowIfCancellationRequested();
            if (element is not null)
            {
                string elementPath = ElementPath(path, index);
                if (conditions.Selection is null
                    || conditions.Selection.Match(conditions.SelectionPath(elementPath)) != ContractSelectionMatch.None)
                {
                    var result = await child.ValidateNestedAsync(element, conditions, token, elementPath).ConfigureAwait(false);
                    AppendIssues(ref issues, result, elementPath);
                }
            }

            index++;
        }

        return issues;
    }

    private static void AppendIssues(
        ref List<ValidationIssue>? issues, Result<TElement, ValidationErrors> result, string elementPath)
    {
        if (!result.TryGetError(out var errors))
        {
            return;
        }

        if (errors is not { HasErrors: true })
        {
            throw new InvalidOperationException("A failed validation must include at least one issue.");
        }

        foreach (var issue in errors.Issues)
        {
            issues ??= [];
            issues.Add(new ValidationIssue(
                ContractPropertyPath.Combine(elementPath, issue.Field), issue.Message, issue.Code));
        }
    }

    private static string ElementPath(string path, int index)
        => path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
}
