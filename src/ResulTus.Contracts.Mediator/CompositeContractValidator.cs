// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts.Mediator;

/// <summary>Validates one request with an explicitly ordered sequence of validation delegates.</summary>
/// <typeparam name="T">The request type.</typeparam>
/// <remarks>
/// Create an instance within the request's service scope when delegates capture scoped services.
/// Delegates run sequentially in the supplied order against the original instance. A successful
/// delegate's returned value is not passed to later validators; validation is not a transformation.
/// Cancellation is propagated as control flow.
/// </remarks>
public sealed class CompositeContractValidator<T> : IContractAsyncValidator<T>
{
    private readonly Func<T, CancellationToken, ValueTask<Result<T, ValidationErrors>>>[] _validators;
    private readonly bool _collectAll;

    /// <summary>Creates a validator from a snapshot of the ordered validation delegates.</summary>
    /// <param name="validators">The validators in execution order.</param>
    /// <param name="collectAll">Whether to collect all failures instead of stopping at the first.</param>
    /// <exception cref="ArgumentNullException">The sequence or a delegate is null.</exception>
    public CompositeContractValidator(
        IEnumerable<Func<T, CancellationToken, ValueTask<Result<T, ValidationErrors>>>> validators,
        bool collectAll = false)
    {
        ArgumentNullException.ThrowIfNull(validators);
        _validators = validators.ToArray();
        if (Array.Exists(_validators, static validator => validator is null))
        {
            throw new ArgumentNullException(nameof(validators));
        }

        _collectAll = collectAll;
    }

    /// <inheritdoc />
    public async ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken)
    {
        List<ValidationIssue>? issues = null;
        foreach (var validator in _validators)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await validator(instance, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!result.TryGetError(out var errors))
            {
                continue;
            }

            if (errors is not { HasErrors: true })
            {
                throw new InvalidOperationException("A failed validation must include at least one issue.");
            }

            if (!_collectAll)
            {
                return Result<T, ValidationErrors>.Failure(errors);
            }

            (issues ??= []).AddRange(errors.Issues);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return issues is null
            ? Result<T, ValidationErrors>.Success(instance)
            : Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }
}
