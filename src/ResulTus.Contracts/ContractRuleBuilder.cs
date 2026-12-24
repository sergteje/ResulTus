// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts;

/// <summary>Configures the ordered validation rules for a single property.</summary>
/// <typeparam name="T">The contract type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public sealed partial class ContractRuleBuilder<T, TProperty> : IContractRuleChain<T>
{
    private readonly ContractRuleConfiguration _configuration;
    private readonly Func<T, TProperty> _getter;
    private readonly List<Rule> _rules = [];
    private string _propertyName;
    private CascadeMode? _cascade;

    internal ContractRuleBuilder(ContractRuleConfiguration configuration, Func<T, TProperty> getter, string propertyName)
    {
        _configuration = configuration;
        _getter = getter;
        _propertyName = propertyName;
    }

    bool IContractRuleChain<T>.HasAsyncRule => _rules.Exists(static rule => rule.Async);

    /// <summary>Rejects null values. Default message: <c>'{PropertyName}' must not be null.</c></summary>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> NotNull()
        => Add(nameof(NotNull), "'{PropertyName}' must not be null.", static (_, value) => value is not null);

    /// <summary>Rejects nulls, blank strings, empty sequences and default value-type values.</summary>
    /// <remarks>Default message: <c>'{PropertyName}' must not be empty.</c></remarks>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> NotEmpty()
        => Add(nameof(NotEmpty), "'{PropertyName}' must not be empty.", static (_, value) =>
        {
            if (value is null)
            {
                return false;
            }

            if (value is string text)
            {
                return !string.IsNullOrWhiteSpace(text);
            }

            if (value is ICollection collection)
            {
                return collection.Count != 0;
            }

            if (value is IEnumerable sequence)
            {
                var enumerator = sequence.GetEnumerator();
                try
                {
                    return enumerator.MoveNext();
                }
                finally
                {
                    (enumerator as IDisposable)?.Dispose();
                }
            }

            return default(TProperty) is null || !EqualityComparer<TProperty>.Default.Equals(value, default!);
        });

    /// <summary>Checks a non-null property with a predicate. Default message: <c>'{PropertyName}' is invalid.</c></summary>
    /// <param name="predicate">A predicate that returns true for valid values.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> Must(Func<TProperty, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Must((_, value) => predicate(value));
    }

    /// <inheritdoc cref="Must(Func{TProperty, bool})"/>
    public ContractRuleBuilder<T, TProperty> Must(Func<T, TProperty, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Add(nameof(Must), "'{PropertyName}' is invalid.", (instance, value) =>
            value is null || predicate(instance, value));
    }

    /// <summary>Checks a non-null property asynchronously. Default message: <c>'{PropertyName}' is invalid.</c></summary>
    /// <param name="predicate">A predicate that receives the validation cancellation token.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> MustAsync(Func<TProperty, CancellationToken, ValueTask<bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return MustAsync((_, value, token) => predicate(value, token));
    }

    /// <inheritdoc cref="MustAsync(Func{TProperty, CancellationToken, ValueTask{bool}})"/>
    public ContractRuleBuilder<T, TProperty> MustAsync(Func<T, TProperty, CancellationToken, ValueTask<bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var rule = new Rule(nameof(MustAsync), "'{PropertyName}' is invalid.",
            (instance, value, token) => value is null ? new(true) : predicate(instance, value, token), Async: true);
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    /// <summary>Runs the preceding rule only when the model condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> When(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Modify(rule =>
        {
            var previous = rule.ModelCondition;
            rule.ModelCondition = previous is null ? condition : instance => previous(instance) && condition(instance);
        });
    }

    /// <summary>Runs the preceding rule only when the model and property condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> When(Func<T, TProperty, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Modify(rule =>
        {
            var previous = rule.ValueCondition;
            rule.ValueCondition = previous is null ? condition
                : (instance, value) => previous(instance, value) && condition(instance, value);
        });
    }

    /// <summary>Runs the preceding rule only when the model condition does not hold.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> Unless(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return When(instance => !condition(instance));
    }

    /// <summary>Runs the preceding rule only when the model and property condition does not hold.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> Unless(Func<T, TProperty, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return When((instance, value) => !condition(instance, value));
    }

    /// <summary>Sets the cascade mode for this property chain.</summary>
    /// <param name="mode">Whether to continue or stop after the first failed rule.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> Cascade(CascadeMode mode)
    {
        _configuration.Change(() => _cascade = mode);
        return this;
    }

    /// <summary>Replaces the field path reported by every rule in this property chain.</summary>
    /// <param name="propertyName">The replacement path.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> OverridePropertyName(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        _configuration.Change(() => _propertyName = propertyName);
        return this;
    }

    async ValueTask<List<ValidationIssue>?> IContractRuleChain<T>.EvaluateAsync(
        T instance, CascadeMode defaultCascade, List<ValidationIssue>? issues, CancellationToken token)
    {
        var hasValue = false;
        TProperty value = default!;
        foreach (var rule in _rules)
        {
            token.ThrowIfCancellationRequested();
            if (rule.ModelCondition?.Invoke(instance) is false)
            {
                continue;
            }

            if (!hasValue)
            {
                value = _getter(instance);
                hasValue = true;
            }

            if (rule.ValueCondition?.Invoke(instance, value) is false)
            {
                continue;
            }

            var valid = await rule.Check(instance, value, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!valid)
            {
                issues ??= [];
                issues.Add(new ValidationIssue(_propertyName,
                    rule.DefaultMessage.Replace("{PropertyName}", _propertyName, StringComparison.Ordinal),
                    $"Contract.{rule.Name}"));
                if ((_cascade ?? defaultCascade) == CascadeMode.Stop)
                {
                    break;
                }
            }
        }

        return issues;
    }

    private ContractRuleBuilder<T, TProperty> Add(string name, string message, Func<T, TProperty, bool> check)
    {
        var rule = new Rule(name, message, (instance, value, _) => new(check(instance, value)));
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    private ContractRuleBuilder<T, TProperty> Modify(Action<Rule> modify)
    {
        _configuration.Change(() =>
        {
            if (_rules.Count == 0)
            {
                throw new InvalidOperationException("Declare a rule before applying a rule modifier.");
            }

            modify(_rules[^1]);
        });
        return this;
    }

    private sealed record Rule(string Name, string DefaultMessage,
        Func<T, TProperty, CancellationToken, ValueTask<bool>> Check, bool Async = false)
    {
        internal Func<T, bool>? ModelCondition { get; set; }
        internal Func<T, TProperty, bool>? ValueCondition { get; set; }
    }
}
