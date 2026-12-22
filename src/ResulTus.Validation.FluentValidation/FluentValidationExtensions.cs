// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using FluentValidation.Results;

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

        var validationResult = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);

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
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        var issues = new List<ValidationIssue>();

        foreach (var validator in validators)
        {
            ThrowIfNullValidator(validator);

            var validationResult = validator.Validate(instance);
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
    public static async ValueTask<Result<T, ValidationErrors>> ValidateAllValueTaskAsync<T>(
        this T instance,
        IEnumerable<IValidator<T>> validators,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(validators);

        var issues = new List<ValidationIssue>();

        foreach (var validator in validators)
        {
            ThrowIfNullValidator(validator);

            var validationResult = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
            if (!validationResult.IsValid)
            {
                AppendIssues(issues, validationResult.Errors);
            }
        }

        return FromIssues(instance, issues);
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

    private static void ThrowIfNullValidator<T>(IValidator<T>? validator)
    {
        if (validator is null)
        {
            throw new ArgumentException("The validators sequence must not contain null entries.", "validators");
        }
    }
}
