// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ResulTus.Contracts;

/// <summary>Configures inline rules for a nested object or collection element.</summary>
/// <typeparam name="T">The nested contract type.</typeparam>
public sealed class ContractChildRuleBuilder<T> : ContractValidator<T>
{
    /// <summary>Starts a chain of rules for a property of the nested contract.</summary>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="getter">A property getter, normally a direct member-access lambda.</param>
    /// <param name="propertyName">An explicit field path, required for computed getters.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>The builder for the new property chain.</returns>
    public new ContractRuleBuilder<T, TProperty> RuleFor<TProperty>(
        Func<T, TProperty> getter,
        string? propertyName = null,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
        => base.RuleFor(getter, propertyName, getterExpression);

    /// <summary>Starts a chain of rules for the elements of a nested collection property.</summary>
    /// <typeparam name="TElement">The collection element type.</typeparam>
    /// <param name="getter">A collection getter, normally a direct member-access lambda.</param>
    /// <param name="propertyName">An explicit field path, required for computed getters.</param>
    /// <param name="getterExpression">The compiler-supplied getter expression.</param>
    /// <returns>The builder for the collection rules and per-element child rules.</returns>
    public new ContractCollectionRuleBuilder<T, TElement> RuleForEach<TElement>(
        Func<T, IEnumerable<TElement>?> getter,
        string? propertyName = null,
        [CallerArgumentExpression(nameof(getter))] string? getterExpression = null)
        => base.RuleForEach(getter, propertyName, getterExpression);

    /// <summary>Applies a model condition to every chain declared inside <paramref name="rules"/>.</summary>
    /// <param name="condition">The condition, evaluated during validation.</param>
    /// <param name="rules">Declares the rules controlled by the condition.</param>
    public new void When(Func<T, bool> condition, Action rules)
        => base.When(condition, rules);

    /// <summary>Applies the inverse of a model condition to chains declared inside <paramref name="rules"/>.</summary>
    /// <param name="condition">The condition, evaluated during validation.</param>
    /// <param name="rules">Declares the rules controlled by the condition.</param>
    public new void Unless(Func<T, bool> condition, Action rules)
        => base.Unless(condition, rules);

    /// <summary>Declares rules that run only when their rule set is explicitly selected.</summary>
    /// <param name="ruleSetName">The rule set name.</param>
    /// <param name="rules">Declares the rules that belong to the rule set.</param>
    public new void RuleSet(string ruleSetName, Action rules)
        => base.RuleSet(ruleSetName, rules);

    internal void UseMessageProvider(Func<string, string, string?>? provider) => MessageProvider = provider;
}
