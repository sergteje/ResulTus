// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using FluentValidation.Results;
using FluentValidation.Internal;

namespace ResulTus.Validation.FluentValidation;

/// <summary>
/// Validates an object with a FluentValidation <see cref="IValidator{T}"/> and returns a
/// <see cref="Result{TSuccess,TError}"/> carrying every failure.
/// </summary>
/// <remarks>
/// FluentValidation is an optional dependency: this assembly is the only one that references it, so
/// consumers using only DataAnnotations never take it transitively.
/// </remarks>
public static class FluentValidationExtensions
{
    /// <summary>
    /// Validates <paramref name="instance"/> with <paramref name="validator"/>.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validator">The validator to run.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when it is valid, or a failure carrying a
    /// <see cref="ValidationErrors"/> with one issue per failure.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instance"/> or <paramref name="validator"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="AsyncValidatorInvokedSynchronouslyException">
    /// The validator contains asynchronous rules; use <see cref="ValidateAsync{T}"/> instead.
    /// </exception>
    public static Result<T, ValidationErrors> Validate<T>(this T instance, IValidator<T> validator)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validator);

        return ToResult(instance, validator.Validate(instance));
    }

    /// <summary>
    /// Validates <paramref name="instance"/> with <paramref name="validator"/>, awaiting any
    /// asynchronous rules.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validator">The validator to run.</param>
    /// <param name="cancellationToken">Forwarded to the validator so in-flight rules can be cancelled.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when it is valid, or a failure carrying a
    /// <see cref="ValidationErrors"/> with one issue per failure.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instance"/> or <paramref name="validator"/> is <c>null</c>.
    /// </exception>
    public static async Task<Result<T, ValidationErrors>> ValidateAsync<T>(
        this T instance,
        IValidator<T> validator,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validator);

        cancellationToken.ThrowIfCancellationRequested();
        var validationResult = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return ToResult(instance, validationResult);
    }

    /// <summary>Validates an instance using native FluentValidation selection and call-local data.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validator">The validator to run.</param>
    /// <param name="options">Configures FluentValidation's selection strategy, for example rulesets or properties.</param>
    /// <param name="rootContextData">Optional data copied into a fresh root context; values are not deep-cloned.</param>
    /// <returns>The instance on success or every failure in validator order.</returns>
    /// <exception cref="ValidationException">Native FluentValidation failure throwing is explicitly enabled by invoking
    /// <c>ThrowOnFailures()</c> in the strategy callback; otherwise validation failures are returned as results.</exception>
    public static Result<T, ValidationErrors> ValidateWithOptions<T>(
        this T instance,
        IValidator<T> validator,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(options);

        return ToResult(instance, validator.Validate(CreateContext(instance, options, SnapshotData(rootContextData))));
    }

    /// <summary>Validates an instance asynchronously using native selection and call-local data.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validator">The validator to run.</param>
    /// <param name="options">Configures the native selection strategy.</param>
    /// <param name="rootContextData">Optional data copied into a fresh root context; values are not deep-cloned.</param>
    /// <param name="cancellationToken">Forwarded to the validator.</param>
    /// <returns>The instance on success or every failure in validator order.</returns>
    /// <exception cref="ValidationException">Native FluentValidation failure throwing is explicitly enabled by invoking
    /// <c>ThrowOnFailures()</c> in the strategy callback; otherwise validation failures are returned as results.</exception>
    public static async Task<Result<T, ValidationErrors>> ValidateWithOptionsAsync<T>(
        this T instance,
        IValidator<T> validator,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(options);

        cancellationToken.ThrowIfCancellationRequested();
        var data = SnapshotData(rootContextData);
        cancellationToken.ThrowIfCancellationRequested();
        var context = CreateContext(instance, options, data);
        cancellationToken.ThrowIfCancellationRequested();
        var validationResult = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return ToResult(instance, validationResult);
    }

    /// <summary>
    /// Validates <paramref name="instance"/> with every validator in <paramref name="validators"/>,
    /// collecting every failure in validator order.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run, in order.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when every validator passes (including an
    /// empty sequence), or a failure carrying a <see cref="ValidationErrors"/> with the issues of
    /// every validator concatenated in order.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instance"/> or <paramref name="validators"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="validators"/> contains a <c>null</c> entry.
    /// </exception>
    /// <exception cref="AsyncValidatorInvokedSynchronouslyException">
    /// A validator contains asynchronous rules; use <see cref="ValidateAllAsync{T}"/> or
    /// <see cref="ValidateAllValueTaskAsync{T}"/> instead.
    /// </exception>
    /// <remarks>
    /// Every validator runs even when an earlier one fails, and no failure is deduplicated.
    /// </remarks>
    public static Result<T, ValidationErrors> ValidateAll<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators)
        => ValidateAllCore(instance, validators, null, null);

    /// <summary>Runs all validators with native selection and a fresh root context for each validator.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run in order.</param>
    /// <param name="options">Configures the native selection strategy separately for each validator.</param>
    /// <param name="rootContextData">Optional data copied independently into each root context; values are not deep-cloned.</param>
    /// <returns>The instance on success or every failure in validator order.</returns>
    /// <exception cref="ValidationException">Native FluentValidation failure throwing is explicitly enabled by invoking
    /// <c>ThrowOnFailures()</c> in the strategy callback; otherwise validation failures are returned as results.</exception>
    public static Result<T, ValidationErrors> ValidateAllWithOptions<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return ValidateAllCore(instance, validators, options, SnapshotData(rootContextData));
    }

    private static Result<T, ValidationErrors> ValidateAllCore<T>(
        T instance,
        IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>>? options,
        IReadOnlyDictionary<string, object>? rootContextData)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        var issues = new List<ValidationIssue>();

        foreach (var validator in validators)
        {
            ThrowIfNullValidator(validator);

            var validationResult = options is null
                ? validator.Validate(instance)
                : validator.Validate(CreateContext(instance, options, rootContextData));
            if (!validationResult.IsValid)
            {
                AppendIssues(issues, validationResult.Errors);
            }
        }

        return FromIssues(instance, issues);
    }

    /// <summary>
    /// Validates <paramref name="instance"/> with every validator in <paramref name="validators"/>,
    /// awaiting asynchronous rules and collecting every failure in validator order.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run sequentially, in order.</param>
    /// <param name="cancellationToken">Forwarded to every validator so in-flight rules can be cancelled.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when every validator passes (including an
    /// empty sequence), or a failure carrying a <see cref="ValidationErrors"/> with the issues of
    /// every validator concatenated in order.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instance"/> or <paramref name="validators"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="validators"/> contains a <c>null</c> entry.
    /// </exception>
    /// <remarks>
    /// Every validator runs even when an earlier one fails, and no failure is deduplicated.
    /// Cancellation surfaces as <see cref="OperationCanceledException"/> rather than as a
    /// validation failure.
    /// </remarks>
    public static Task<Result<T, ValidationErrors>> ValidateAllAsync<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        CancellationToken cancellationToken = default)
        => instance.ValidateAllValueTaskAsync(validators, cancellationToken).AsTask();

    /// <summary>
    /// Validates <paramref name="instance"/> with every validator in <paramref name="validators"/>,
    /// awaiting asynchronous rules through a <see cref="ValueTask{TResult}"/> and collecting every
    /// failure in validator order.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run sequentially, in order.</param>
    /// <param name="cancellationToken">Forwarded to every validator so in-flight rules can be cancelled.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when every validator passes (including an
    /// empty sequence), or a failure carrying a <see cref="ValidationErrors"/> with the issues of
    /// every validator concatenated in order.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instance"/> or <paramref name="validators"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="validators"/> contains a <c>null</c> entry.
    /// </exception>
    /// <remarks>
    /// Every validator runs even when an earlier one fails, and no failure is deduplicated.
    /// Cancellation surfaces as <see cref="OperationCanceledException"/> rather than as a
    /// validation failure.
    /// </remarks>
    public static ValueTask<Result<T, ValidationErrors>> ValidateAllValueTaskAsync<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        CancellationToken cancellationToken = default)
        => ValidateAllAsyncCore(instance, validators, null, null, cancellationToken);

    /// <summary>Runs all validators asynchronously using native selection and independent root contexts.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run sequentially in order.</param>
    /// <param name="options">Configures the native selection strategy separately for each validator.</param>
    /// <param name="rootContextData">Optional data copied independently into each root context; values are not deep-cloned.</param>
    /// <param name="cancellationToken">Forwarded to each validator.</param>
    /// <returns>The instance on success or every failure in validator order.</returns>
    /// <exception cref="ValidationException">Native FluentValidation failure throwing is explicitly enabled by invoking
    /// <c>ThrowOnFailures()</c> in the strategy callback; otherwise validation failures are returned as results.</exception>
    public static Task<Result<T, ValidationErrors>> ValidateAllWithOptionsAsync<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData = null,
        CancellationToken cancellationToken = default)
        => instance.ValidateAllWithOptionsValueTaskAsync(validators, options, rootContextData, cancellationToken).AsTask();

    /// <summary>Runs all validators asynchronously using native selection and independent root contexts.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="validators">The validators to run sequentially in order.</param>
    /// <param name="options">Configures the native selection strategy separately for each validator.</param>
    /// <param name="rootContextData">Optional data copied independently into each root context; values are not deep-cloned.</param>
    /// <param name="cancellationToken">Forwarded to each validator.</param>
    /// <returns>The instance on success or every failure in validator order.</returns>
    /// <exception cref="ValidationException">Native FluentValidation failure throwing is explicitly enabled by invoking
    /// <c>ThrowOnFailures()</c> in the strategy callback; otherwise validation failures are returned as results.</exception>
    public static async ValueTask<Result<T, ValidationErrors>> ValidateAllWithOptionsValueTaskAsync<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        return await ValidateAllAsyncCore(instance, validators, options, rootContextData, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async ValueTask<Result<T, ValidationErrors>> ValidateAllAsyncCore<T>(
        T instance,
        IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>>? options,
        IReadOnlyDictionary<string, object>? rootContextData,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        cancellationToken.ThrowIfCancellationRequested();
        var data = SnapshotData(rootContextData);
        cancellationToken.ThrowIfCancellationRequested();
        var issues = new List<ValidationIssue>();

        // Observe cancellation on either side of user-controlled enumeration and before projection.
        // Dispose the enumerator before the final check, since disposal can also request cancellation.
        using (var enumerator = validators.GetEnumerator())
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!enumerator.MoveNext())
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var validator = enumerator.Current;
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfNullValidator(validator);

                ValidationResult validationResult;
                if (options is null)
                {
                    validationResult = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var context = CreateContext(instance, options, data);
                    cancellationToken.ThrowIfCancellationRequested();
                    validationResult = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (!validationResult.IsValid)
                {
                    AppendIssues(issues, validationResult.Errors);
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return FromIssues(instance, issues);
    }

    private static Dictionary<string, object>? SnapshotData(IReadOnlyDictionary<string, object>? data)
        => data is null ? null : new Dictionary<string, object>(data);

    private static ValidationContext<T> CreateContext<T>(
        T instance,
        Action<ValidationStrategy<T>> options,
        IReadOnlyDictionary<string, object>? rootContextData)
    {
        var context = ValidationContext<T>.CreateWithOptions(instance, options);
        if (rootContextData is not null)
        {
            foreach (var pair in rootContextData)
            {
                context.RootContextData.Add(pair.Key, pair.Value);
            }
        }

        return context;
    }

    /// <summary>
    /// Projects a FluentValidation <see cref="ValidationResult"/> onto a
    /// <see cref="Result{TSuccess,TError}"/>.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance that was validated.</param>
    /// <param name="validationResult">The validator's verdict.</param>
    /// <returns>The projected result.</returns>
    private static Result<T, ValidationErrors> ToResult<T>(T instance, ValidationResult validationResult)
    {
        if (validationResult.IsValid)
        {
            return Result<T, ValidationErrors>.Success(instance);
        }

        var issues = new List<ValidationIssue>(validationResult.Errors.Count);
        AppendIssues(issues, validationResult.Errors);

        return Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }

    private static Result<T, ValidationErrors> FromIssues<T>(T instance, List<ValidationIssue> issues)
        => issues.Count == 0
            ? Result<T, ValidationErrors>.Success(instance)
            : Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));

    private static void AppendIssues(List<ValidationIssue> issues, IReadOnlyList<ValidationFailure> failures)
    {
        foreach (var failure in failures)
        {
            issues.Add(new ValidationIssue(
                failure.PropertyName ?? string.Empty,
                failure.ErrorMessage,
                failure.ErrorCode));
        }
    }

    /// <summary>Runs a validator once and reports native error, warning and information severity.</summary>
    /// <remarks>Options and root data are call-local; CustomState is not copied into the report.</remarks>
    public static ValidationReport ValidateReport<T>(
        this T instance, IValidator<T> validator,
        Action<ValidationStrategy<T>>? options = null,
        IReadOnlyDictionary<string, object>? rootContextData = null)
    {
        ArgumentNullException.ThrowIfNull(validator);
        return instance.ValidateAllReport([validator], options, rootContextData);
    }

    /// <summary>Runs validators in order and reports all native incidents, including duplicates.</summary>
    /// <remarks>Each validator receives a fresh context when options or root data are supplied.</remarks>
    public static ValidationReport ValidateAllReport<T>(
        this T instance, IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>>? options = null,
        IReadOnlyDictionary<string, object>? rootContextData = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        var data = SnapshotData(rootContextData);
        var incidents = new List<ValidationIncident>();
        foreach (var validator in validators)
        {
            ThrowIfNullValidator(validator);
            var outcome = options is null && data is null
                ? validator.Validate(instance)
                : validator.Validate(CreateContext(instance, options ?? (static _ => { }), data));
            AppendIncidents(incidents, outcome.Errors);
        }

        return new ValidationReport(incidents);
    }

    /// <summary>Runs a validator once asynchronously and reports native severities.</summary>
    /// <remarks>Cancellation is propagated rather than returned as an incident.</remarks>
    public static ValueTask<ValidationReport> ValidateReportAsync<T>(
        this T instance, IValidator<T> validator,
        Action<ValidationStrategy<T>>? options = null,
        IReadOnlyDictionary<string, object>? rootContextData = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(validator);
        return instance.ValidateAllReportAsync([validator], options, rootContextData, cancellationToken);
    }

    /// <summary>Runs validators sequentially and reports all native incidents asynchronously.</summary>
    /// <remarks>Cancellation is observed before and after each validator, even if it ignores the token.</remarks>
    public static async ValueTask<ValidationReport> ValidateAllReportAsync<T>(
        this T instance, IEnumerable<IValidator<T>> validators,
        Action<ValidationStrategy<T>>? options = null,
        IReadOnlyDictionary<string, object>? rootContextData = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        cancellationToken.ThrowIfCancellationRequested();
        var data = SnapshotData(rootContextData);
        cancellationToken.ThrowIfCancellationRequested();
        var incidents = new List<ValidationIncident>();
        using (var enumerator = validators.GetEnumerator())
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!enumerator.MoveNext())
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                var validator = enumerator.Current;
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfNullValidator(validator);

                ValidationResult outcome;
                if (options is null && data is null)
                {
                    outcome = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var context = CreateContext(instance, options ?? (static _ => { }), data);
                    cancellationToken.ThrowIfCancellationRequested();
                    outcome = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
                AppendIncidents(incidents, outcome.Errors);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ValidationReport(incidents);
    }

    private static void AppendIncidents(List<ValidationIncident> incidents, IReadOnlyList<ValidationFailure> failures)
    {
        foreach (var failure in failures)
        {
            var severity = failure.Severity switch
            {
                Severity.Warning => ValidationSeverity.Warning,
                Severity.Info => ValidationSeverity.Information,
                _ => ValidationSeverity.Error,
            };
            incidents.Add(new ValidationIncident(
                new ValidationIssue(failure.PropertyName ?? string.Empty, failure.ErrorMessage, failure.ErrorCode), severity));
        }
    }

    private static void ThrowIfNullValidator<T>(IValidator<T>? validator)
    {
        if (validator is null)
        {
            throw new ArgumentException("The validators sequence must not contain null entries.", "validators");
        }
    }
}
