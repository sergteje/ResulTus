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
    private readonly ContractValidator<T>[]? _selectedValidators;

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

    private CompositeContractValidator(ContractValidator<T>[] validators, bool collectAll)
        : this(Array.ConvertAll(validators,
            static validator => new Func<T, CancellationToken, ValueTask<Result<T, ValidationErrors>>>(validator.ValidateAsync)), collectAll)
        => _selectedValidators = validators;

    /// <summary>Creates an ordered composite supporting explicit request validation selections.</summary>
    /// <param name="validators">Fluent validators in execution order.</param>
    /// <param name="collectAll">Whether to collect all failures instead of stopping at the first.</param>
    /// <returns>A composite that accepts selection by the mediator behavior.</returns>
    /// <remarks>Each validator receives the same selection; each must support the requested property paths.</remarks>
    public static CompositeContractValidator<T> CreateSelected(
        IEnumerable<ContractValidator<T>> validators, bool collectAll = false)
    {
        ArgumentNullException.ThrowIfNull(validators);
        var snapshot = validators.ToArray();
        if (Array.Exists(snapshot, static validator => validator is null))
        {
            throw new ArgumentNullException(nameof(validators));
        }

        return new(snapshot, collectAll);
    }

    /// <inheritdoc />
    public ValueTask<Result<T, ValidationErrors>> ValidateAsync(T instance, CancellationToken cancellationToken)
        => ValidateCoreAsync(instance, cancellationToken, null);

    internal ValueTask<Result<T, ValidationErrors>> ValidateSelectedAsync(
        T instance, ContractValidationSelection<T> selection, CancellationToken cancellationToken)
    {
        if (_selectedValidators is null)
        {
            throw new InvalidOperationException("This composite does not support request validation selection. Use CreateSelected or return null from the selector.");
        }

        return ValidateCoreAsync(instance, cancellationToken, selection);
    }

    private async ValueTask<Result<T, ValidationErrors>> ValidateCoreAsync(
        T instance, CancellationToken cancellationToken, ContractValidationSelection<T>? selection)
    {
        List<ValidationIssue>? issues = null;
        for (var index = 0; index < _validators.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = selection is null
                ? await _validators[index](instance, cancellationToken).ConfigureAwait(false)
                : await selection.ValidateAsync(_selectedValidators![index], instance, cancellationToken).ConfigureAwait(false);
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
