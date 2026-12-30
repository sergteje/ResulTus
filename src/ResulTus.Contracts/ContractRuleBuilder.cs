// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ResulTus.Validation;

namespace ResulTus.Contracts;

internal delegate ValueTask<List<ValidationIssue>?> ContractIssueRule<T, TProperty>(
    T instance, TProperty value, string prefix, string propertyPath, string defaultCode,
    ContractConditionCache conditions, CancellationToken token);

/// <summary>Configures the ordered validation rules for a single property.</summary>
/// <typeparam name="T">The contract type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public sealed partial class ContractRuleBuilder<T, TProperty> : IContractRuleChain<T>
{
    private readonly ContractRuleConfiguration _configuration;
    private readonly Func<T, TProperty> _getter;
    private readonly Func<T, bool>[] _validatorConditions;
    private readonly string[] _ruleSets;
    private readonly Func<string, string, string?>? _messageProvider;
    private readonly List<Rule> _rules = [];
    private string _propertyName;
    private CascadeMode? _cascade;

    internal ContractRuleBuilder(
        ContractRuleConfiguration configuration,
        Func<T, TProperty> getter,
        string propertyName,
        Func<T, bool>[] validatorConditions,
        string[] ruleSets,
        Func<string, string, string?>? messageProvider = null)
    {
        _configuration = configuration;
        _getter = getter;
        _propertyName = propertyName;
        _validatorConditions = validatorConditions;
        _ruleSets = ruleSets;
        _messageProvider = messageProvider;
    }

    bool IContractRuleChain<T>.HasAsyncRule => _rules.Exists(static rule => rule.Async);

    void IContractRuleChain<T>.ValidateRuleDependencies(HashSet<string> earlier)
    {
        foreach (var rule in _rules)
        {
            if (rule.Dependencies is { } prerequisites)
            {
                foreach (string prerequisite in prerequisites)
                {
                    if (!earlier.Contains(prerequisite))
                    {
                        throw new InvalidOperationException(
                            $"Rule dependency '{prerequisite}' must identify an earlier named rule in this validator.");
                    }
                }
            }

            if (rule.Id is { } id && !earlier.Add(id))
            {
                throw new InvalidOperationException($"Rule identity '{id}' is duplicated in this validator.");
            }
        }
    }

    internal Func<string, string, string?>? MessageProvider => _messageProvider;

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

    /// <summary>Checks a non-null property with caller data supplied through a typed validation context.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="predicate">The instance, property and context predicate.</param>
    /// <returns>This builder.</returns>
    /// <remarks>An evaluated rule requires a matching context even if the property is null.</remarks>
    public ContractRuleBuilder<T, TProperty> MustWithContext<TData>(
        Func<T, TProperty, ContractValidationContext<TData>, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var rule = new Rule(nameof(MustWithContext), "'{PropertyName}' is invalid.", static (_, _, _) => new(true))
        {
            ContextCheck = (instance, value, conditions, _) =>
            {
                var context = conditions.GetContext<TData>();
                return new(value is null || predicate(instance, value, context));
            },
        };
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    /// <summary>Checks a non-null property asynchronously with caller data from a typed validation context.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="predicate">The instance, property, context and cancellation token predicate.</param>
    /// <returns>This builder.</returns>
    /// <remarks>An evaluated rule requires a matching context even if the property is null.</remarks>
    public ContractRuleBuilder<T, TProperty> MustAsyncWithContext<TData>(
        Func<T, TProperty, ContractValidationContext<TData>, CancellationToken, ValueTask<bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var rule = new Rule(nameof(MustAsyncWithContext), "'{PropertyName}' is invalid.", static (_, _, _) => new(true), Async: true)
        {
            ContextCheck = (instance, value, conditions, token) =>
            {
                var context = conditions.GetContext<TData>();
                return value is null ? new(true) : predicate(instance, value, context, token);
            },
        };
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    /// <summary>Runs the preceding rule only when the model condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> When(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Modify(rule => (rule.ModelConditions ??= []).Add(condition));
    }

    /// <summary>Runs the preceding rule only when the model and property condition holds.</summary>
    /// <param name="condition">The condition evaluated during validation.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> When(Func<T, TProperty, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Modify(rule => (rule.ValueConditions ??= []).Add(condition));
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

    /// <summary>Adds a nested validator that runs when the property value is not null.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validator">The child validator.</param>
    /// <returns>This builder.</returns>
    /// <remarks>Child issues are prefixed with this property path, preserving child order.</remarks>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(IContractValidator<TChild> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        EnsureChildType<TChild>();
        return AddIssueRule("SetValidator", (_, value, _, path, _, _, _) =>
            new(value is null ? null : PrefixIssues(validator.Validate((TChild)(object)value), path)), asyncRule: false);
    }

    /// <summary>Adds an asynchronous nested validator that runs when the property value is not null.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validator">The child validator.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(IContractAsyncValidator<TChild> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        EnsureChildType<TChild>();
        return AddIssueRule("SetValidator",
            (_, value, _, path, _, _, token) => ValidateAsync(validator, value, path, token), asyncRule: true);
    }

    /// <summary>Adds a fluent or generated validator that implements both validator interfaces.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validator">The child validator.</param>
    /// <returns>This builder.</returns>
    /// <remarks>
    /// The synchronous validation path rejects a child that declares asynchronous rules; use
    /// <see cref="ContractValidator{T}.ValidateAsync(T,System.Threading.CancellationToken)"/> on the parent in that case.
    /// </remarks>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(ContractValidator<TChild> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        EnsureChildType<TChild>();
        return AddFluentValidator(validator);
    }

    /// <summary>Resolves a child validator from a factory when validating a non-null property.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validatorFactory">Returns the child validator.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(Func<IContractValidator<TChild>> validatorFactory)
    {
        ArgumentNullException.ThrowIfNull(validatorFactory);
        EnsureChildType<TChild>();
        return AddIssueRule("SetValidator", (_, value, _, path, _, _, _) =>
            new(value is null ? null : PrefixIssues(Resolve(validatorFactory).Validate((TChild)(object)value), path)), asyncRule: false);
    }

    /// <summary>Resolves an asynchronous child validator from a factory when validating a non-null property.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validatorFactory">Returns the child validator.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(Func<IContractAsyncValidator<TChild>> validatorFactory)
    {
        ArgumentNullException.ThrowIfNull(validatorFactory);
        EnsureChildType<TChild>();
        return AddIssueRule("SetValidator",
            (_, value, _, path, _, _, token) => ValidateAsync(Resolve(validatorFactory), value, path, token), asyncRule: true);
    }

    /// <summary>Resolves a fluent child validator from a factory when validating a non-null property.</summary>
    /// <typeparam name="TChild">The validated child type; a nullable reference property or nullable value type is unwrapped.</typeparam>
    /// <param name="validatorFactory">Returns the child validator.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> SetValidator<TChild>(Func<ContractValidator<TChild>> validatorFactory)
    {
        ArgumentNullException.ThrowIfNull(validatorFactory);
        EnsureChildType<TChild>();
        return AddIssueRule("SetValidator", (_, value, _, path, _, conditions, token) =>
        {
            if (value is null)
            {
                return new((List<ValidationIssue>?)null);
            }

            var child = Resolve(validatorFactory);
            var childValue = (TChild)(object)value;
            if (child.HasAsyncRules)
            {
                if (conditions.IsSynchronous)
                {
                    throw new InvalidOperationException(
                        "The nested validator has asynchronous rules. Use ValidateAsync instead.");
                }

                return ValidateFluentAsync(child, childValue, path, conditions, token);
            }

            return new(PrefixIssues(child.ValidateNested(childValue, conditions, token, path), path));
        }, asyncRule: false, traversesChildren: true);
    }

    /// <summary>Declares inline rules for a nested object when the property value is not null.</summary>
    /// <param name="rules">Configures the child rules.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> ChildRules(Action<ContractChildRuleBuilder<TProperty>> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var child = new ContractChildRuleBuilder<TProperty>();
        child.UseMessageProvider(_messageProvider);
        rules(child);
        return AddFluentValidator(child);
    }

    /// <summary>Adds a custom synchronous rule that can report one or more failures.</summary>
    /// <param name="rule">Custom validation action.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> Custom(Action<TProperty, ContractRuleContext<T, TProperty>> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return Custom((_, value, context) => rule(value, context));
    }

    /// <inheritdoc cref="Custom(Action{TProperty, ContractRuleContext{T, TProperty}})"/>
    public ContractRuleBuilder<T, TProperty> Custom(Action<T, TProperty, ContractRuleContext<T, TProperty>> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return AddIssueRule(nameof(Custom), (instance, value, prefix, path, code, _, _) =>
        {
            var context = new ContractRuleContext<T, TProperty>(instance, value, prefix, path, code);
            rule(instance, value, context);
            return new(context.TakeFailures());
        }, asyncRule: false);
    }

    /// <summary>Adds a custom asynchronous rule that can report one or more failures.</summary>
    /// <param name="rule">Custom validation action; it receives the validation cancellation token.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> CustomAsync(
        Func<TProperty, ContractRuleContext<T, TProperty>, CancellationToken, ValueTask> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return CustomAsync((_, value, context, token) => rule(value, context, token));
    }

    /// <inheritdoc cref="CustomAsync(Func{TProperty, ContractRuleContext{T, TProperty}, CancellationToken, ValueTask})"/>
    public ContractRuleBuilder<T, TProperty> CustomAsync(
        Func<T, TProperty, ContractRuleContext<T, TProperty>, CancellationToken, ValueTask> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return AddIssueRule(nameof(CustomAsync), async (instance, value, prefix, path, code, _, token) =>
        {
            var context = new ContractRuleContext<T, TProperty>(instance, value, prefix, path, code);
            await rule(instance, value, context, token).ConfigureAwait(false);
            return context.TakeFailures();
        }, asyncRule: true);
    }

    async ValueTask<List<ValidationIssue>?> IContractRuleChain<T>.EvaluateAsync(
        T instance, string prefix, string[] ruleSets, CascadeMode defaultCascade, List<ValidationIssue>? issues,
        ContractConditionCache conditions, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!AppliesTo(ruleSets))
        {
            return issues;
        }

        var propertyPath = ContractPropertyPath.Combine(prefix, _propertyName);
        var match = ContractSelectionMatch.Full;
        if (conditions.Selection is { } selection)
        {
            if (_rules.Count == 0)
            {
                return issues;
            }

            match = selection.Match(conditions.SelectionPath(propertyPath), resolve: true);
            if (match == ContractSelectionMatch.None
                || (match == ContractSelectionMatch.Descendant && !_rules.Exists(static rule => rule.TraversesChildren)))
            {
                return issues;
            }
        }

        var dependencies = conditions as ContractDependencyConditionCache;
        bool? modelApplies = null;
        if (dependencies is null)
        {
            // Preserve the established eager chain-condition behavior when no identities
            // or dependencies were configured.
            if (!EvaluateModelConditions(_validatorConditions, instance, conditions, token))
            {
                return issues;
            }

            modelApplies = true;
        }

        var hasValue = false;
        TProperty value = default!;
        Dictionary<Delegate, bool>? valueConditions = null;
        foreach (var rule in _rules)
        {
            token.ThrowIfCancellationRequested();
            if (match == ContractSelectionMatch.Descendant && !rule.TraversesChildren)
            {
                continue;
            }

            if (dependencies is not null)
            {
                var decision = dependencies.Check(rule.Dependencies);
                if (decision == ContractDependencyDecision.PrerequisiteFailed)
                {
                    dependencies.Record(rule.Id, passed: false);
                    continue;
                }

                if (decision == ContractDependencyDecision.PrerequisiteUnavailable)
                {
                    dependencies.Record(rule.Id, passed: false);
                    issues ??= [];
                    issues.Add(new ValidationIssue(propertyPath, "A prerequisite rule was not evaluated.",
                        "Contract.DependencyUnavailable"));
                    if ((_cascade ?? defaultCascade) == CascadeMode.Stop)
                    {
                        break;
                    }

                    continue;
                }

                modelApplies ??= EvaluateModelConditions(_validatorConditions, instance, conditions, token);
                if (modelApplies == false)
                {
                    break;
                }
            }

            if (rule.ModelConditions is { } modelConditions
                && !EvaluateModelConditions(modelConditions, instance, conditions, token))
            {
                continue;
            }

            if (!hasValue)
            {
                value = _getter(instance);
                token.ThrowIfCancellationRequested();
                hasValue = true;
            }

            if (rule.ValueConditions is { } valuePredicates)
            {
                bool applies = true;
                foreach (var condition in valuePredicates)
                {
                    token.ThrowIfCancellationRequested();
                    applies = ContractConditionCache.EvaluateValue(ref valueConditions, condition, instance, value);
                    token.ThrowIfCancellationRequested();
                    if (!applies)
                    {
                        break;
                    }
                }

                if (!applies)
                {
                    continue;
                }
            }

            var defaultCode = rule.CustomCode ?? $"Contract.{rule.Name}";
            if (rule.IssueRule is not null)
            {
                var produced = await rule.IssueRule(
                    instance, value, prefix, propertyPath, defaultCode, conditions, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                dependencies?.Record(rule.Id, passed: produced is not { Count: > 0 });
                if (produced is { Count: > 0 })
                {
                    issues ??= [];
                    issues.AddRange(produced);
                    if ((_cascade ?? defaultCascade) == CascadeMode.Stop)
                    {
                        break;
                    }
                }

                continue;
            }

            var valid = await (rule.ContextCheck is null
                ? rule.Check(instance, value, token)
                : rule.ContextCheck(instance, value, conditions, token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            dependencies?.Record(rule.Id, passed: valid);
            if (!valid)
            {
                issues ??= [];
                var message = RenderMessage(rule, instance, value, propertyPath, defaultCode, conditions.Culture, token);
                token.ThrowIfCancellationRequested();
                issues.Add(new ValidationIssue(propertyPath, message, defaultCode));
                if ((_cascade ?? defaultCascade) == CascadeMode.Stop)
                {
                    break;
                }
            }
        }

        return issues;
    }

    private static bool EvaluateModelConditions(
        IReadOnlyList<Func<T, bool>> predicates, T instance, ContractConditionCache conditions, CancellationToken token)
    {
        // Evaluate each configured predicate separately so cancellation between predicates prevents
        // subsequent callbacks even when the previous predicate would normally allow them.
        for (int index = 0; index < predicates.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            bool applies = conditions.Evaluate(predicates[index], instance);
            token.ThrowIfCancellationRequested();
            if (!applies)
            {
                return false;
            }
        }

        return true;
    }

    internal void AddElementRule(string name, bool asyncRule,
        Func<TProperty, string, ContractConditionCache, CancellationToken, ValueTask<List<ValidationIssue>?>> evaluate)
        => AddIssueRule(name, (_, value, _, path, _, conditions, token) => evaluate(value, path, conditions, token),
            asyncRule, traversesChildren: true);

    private ContractRuleBuilder<T, TProperty> Add(string name, string message, Func<T, TProperty, bool> check)
    {
        var rule = new Rule(name, message, (instance, value, _) => new(check(instance, value)));
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    private ContractRuleBuilder<T, TProperty> AddWithValues(
        string name, string message, Func<TProperty, bool> check,
        Func<TProperty, ContractMessageValues> describe)
    {
        var rule = new Rule(name, message, (_, value, _) => new(check(value)))
        {
            Describe = (_, value) => describe(value),
        };
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    private ContractRuleBuilder<T, TProperty> AddIssueRule(
        string name, ContractIssueRule<T, TProperty> issueRule, bool asyncRule, bool traversesChildren = false)
    {
        var rule = new Rule(name, string.Empty, static (_, _, _) => new(true), Async: asyncRule)
        {
            IssueRule = issueRule,
            TraversesChildren = traversesChildren,
        };
        _configuration.Change(() => _rules.Add(rule));
        return this;
    }

    private ContractRuleBuilder<T, TProperty> AddFluentValidator<TChild>(ContractValidator<TChild> validator)
        => validator.HasAsyncRules
            ? AddIssueRule("SetValidator",
                (_, value, _, path, _, conditions, token) => ValidateFluentAsync(validator, value, path, conditions, token),
                asyncRule: true, traversesChildren: true)
            : AddIssueRule("SetValidator", (_, value, _, path, _, conditions, token) =>
                new(value is null ? null : PrefixIssues(validator.ValidateNested((TChild)(object)value, conditions, token, path), path)),
                asyncRule: false, traversesChildren: true);

    private static async ValueTask<List<ValidationIssue>?> ValidateFluentAsync<TChild>(
        ContractValidator<TChild> validator, object? value, string path, ContractConditionCache conditions, CancellationToken token)
    {
        if (value is null)
        {
            return null;
        }

        return PrefixIssues(await validator.ValidateNestedAsync((TChild)value, conditions, token, path).ConfigureAwait(false), path);
    }

    private static async ValueTask<List<ValidationIssue>?> ValidateAsync<TChild>(
        IContractAsyncValidator<TChild> validator, object? value, string path, CancellationToken token)
    {
        if (value is null)
        {
            return null;
        }

        var result = await validator.ValidateAsync((TChild)value, token).ConfigureAwait(false);
        return result.TryGetError(out var errors) ? PrefixIssues(errors, path) : null;
    }

    private static TValidator Resolve<TValidator>(Func<TValidator> factory)
        where TValidator : class
        => factory() ?? throw new InvalidOperationException("The validator factory returned null.");

    private static void EnsureChildType<TChild>()
    {
        var propertyType = typeof(TProperty);
        var childType = typeof(TChild);
        if (propertyType != childType && Nullable.GetUnderlyingType(propertyType) != childType)
        {
            throw new InvalidOperationException(
                $"A validator for '{childType}' cannot validate property type '{propertyType}'.");
        }
    }

    private static List<ValidationIssue>? PrefixIssues(ValidationErrors? errors, string prefix)
    {
        if (errors is null || errors.Issues.Count == 0)
        {
            throw new InvalidOperationException("A failed validation must include at least one issue.");
        }

        var mapped = new List<ValidationIssue>(errors.Issues.Count);
        foreach (var issue in errors.Issues)
        {
            mapped.Add(new ValidationIssue(
                ContractPropertyPath.Combine(prefix, issue.Field), issue.Message, issue.Code));
        }

        return mapped;
    }

    private static List<ValidationIssue>? PrefixIssues<TChild>(
        Result<TChild, ValidationErrors> result, string prefix)
        => result.TryGetError(out var errors) ? PrefixIssues(errors, prefix) : null;

    private string RenderMessage(Rule rule, T instance, TProperty value, string propertyPath, string code,
        CultureInfo culture, CancellationToken token)
    {
        if (rule.ModelMessage is not null)
        {
            return rule.ModelMessage(instance);
        }

        if (rule.ValueMessage is not null)
        {
            return rule.ValueMessage(instance, value);
        }

        var values = rule.Describe is null
            ? new ContractMessageValues(propertyPath, value)
            : rule.Describe(instance, value) with { PropertyName = propertyPath };
        token.ThrowIfCancellationRequested();
        if (rule.MessageArguments is not null)
        {
            values = values with { Arguments = rule.MessageArguments };
        }

        var template = rule.CustomMessage ?? rule.DefaultMessage;
        if (_messageProvider is not null)
        {
            template = _messageProvider(code, template) ?? template;
            token.ThrowIfCancellationRequested();
        }

        return ContractMessageFormatter.Format(template, values, culture);
    }

    private bool AppliesTo(string[] selectedRuleSets)
    {
        if (_ruleSets.Length == 0)
        {
            return selectedRuleSets.Length == 0;
        }

        if (selectedRuleSets.Length == 0)
        {
            return false;
        }

        foreach (string owned in _ruleSets)
        {
            foreach (string selected in selectedRuleSets)
            {
                if (string.Equals(owned, selected, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Replaces the failure message for the preceding rule with a template.</summary>
    /// <param name="message">The template; placeholders are documented in the Contracts guide.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> WithMessage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return Modify(rule =>
        {
            rule.CustomMessage = message;
            rule.ModelMessage = null;
            rule.ValueMessage = null;
        });
    }

    /// <summary>Replaces the failure message for the preceding rule using a template and positional arguments.</summary>
    /// <param name="message">The template.</param>
    /// <param name="arguments">Values addressed by <c>{0}</c>, <c>{1}</c>, and so on.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> WithMessage(string message, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(arguments);
        Modify(rule =>
        {
            rule.CustomMessage = message;
            rule.ModelMessage = null;
            rule.ValueMessage = null;
            rule.MessageArguments = arguments;
        });
        return this;
    }

    /// <summary>Replaces the failure message for the preceding rule with a model-derived message.</summary>
    /// <param name="message">A function returning the final message.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> WithMessage(Func<T, string> message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Modify(rule =>
        {
            rule.CustomMessage = null;
            rule.ModelMessage = message;
            rule.ValueMessage = null;
        });
    }

    /// <summary>Replaces the failure message for the preceding rule with a model-and-property-derived message.</summary>
    /// <param name="message">A function receiving the model and property value and returning the final message.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> WithMessage(Func<T, TProperty, string> message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Modify(rule =>
        {
            rule.CustomMessage = null;
            rule.ModelMessage = null;
            rule.ValueMessage = message;
        });
    }

    /// <summary>Replaces the error code for the preceding rule.</summary>
    /// <param name="errorCode">The custom machine-readable code.</param>
    /// <returns>This builder.</returns>
    public ContractRuleBuilder<T, TProperty> WithErrorCode(string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return Modify(rule => rule.CustomCode = errorCode);
    }

    /// <summary>Assigns an ordinal, validator-local identity to the preceding validation rule.</summary>
    /// <param name="id">A nonempty identity, unique within this configured validator.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">The identity is blank.</exception>
    public ContractRuleBuilder<T, TProperty> WithRuleId(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return Modify(rule =>
        {
            rule.Id = id;
            _configuration.HasRuleDependencies = true;
        });
    }

    /// <summary>Requires earlier named rules in this validator to have passed in the current execution.</summary>
    /// <param name="prerequisites">One or more ordinal identities of earlier rules in execution order.</param>
    /// <returns>This builder.</returns>
    /// <remarks>A failed prerequisite suppresses this rule. An unevaluated prerequisite reports
    /// <c>Contract.DependencyUnavailable</c> rather than implicitly executing an excluded rule.</remarks>
    /// <exception cref="ArgumentException">No identities are supplied or an identity is blank.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="prerequisites"/> is null.</exception>
    public ContractRuleBuilder<T, TProperty> DependsOn(params string[] prerequisites)
    {
        ArgumentNullException.ThrowIfNull(prerequisites);
        if (prerequisites.Length == 0)
        {
            throw new ArgumentException("At least one prerequisite is required.", nameof(prerequisites));
        }

        foreach (string prerequisite in prerequisites)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(prerequisite);
        }

        return Modify(rule =>
        {
            rule.Dependencies ??= [];
            foreach (string prerequisite in prerequisites)
            {
                if (!rule.Dependencies.Contains(prerequisite))
                {
                    rule.Dependencies.Add(prerequisite);
                }
            }

            _configuration.HasRuleDependencies = true;
        });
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
        internal Func<T, TProperty, ContractConditionCache, CancellationToken, ValueTask<bool>>? ContextCheck { get; set; }
        internal List<Func<T, bool>>? ModelConditions { get; set; }
        internal List<Func<T, TProperty, bool>>? ValueConditions { get; set; }
        internal Func<T, TProperty, ContractMessageValues>? Describe { get; set; }
        internal ContractIssueRule<T, TProperty>? IssueRule { get; set; }
        internal bool TraversesChildren { get; init; }
        internal string? Id { get; set; }
        internal List<string>? Dependencies { get; set; }
        internal string? CustomMessage { get; set; }
        internal Func<T, string>? ModelMessage { get; set; }
        internal Func<T, TProperty, string>? ValueMessage { get; set; }
        internal object?[]? MessageArguments { get; set; }
        internal string? CustomCode { get; set; }
    }
}
