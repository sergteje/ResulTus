// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Validation;

namespace ResulTus.Contracts.Mediator;

/// <summary>An immutable, explicit selection for one fluent validation execution.</summary>
/// <typeparam name="TRequest">The contract request type.</typeparam>
/// <remarks>Names and paths are snapshotted. Caller context follows the Contracts concurrency contract.</remarks>
public sealed class ContractValidationSelection<TRequest>
{
    private readonly Func<ContractValidator<TRequest>, TRequest, CancellationToken, ValueTask<Result<TRequest, ValidationErrors>>> _validate;

    private ContractValidationSelection(
        Func<ContractValidator<TRequest>, TRequest, CancellationToken, ValueTask<Result<TRequest, ValidationErrors>>> validate)
        => _validate = validate;

    /// <summary>Creates a selection of rule sets and optionally property paths.</summary>
    /// <param name="ruleSets">Names to select; omitted or empty means the default chains.</param>
    /// <param name="propertyPaths">Paths to select; null means all paths in the selected chains.</param>
    /// <returns>The selection.</returns>
    public static ContractValidationSelection<TRequest> Create(
        IEnumerable<string>? ruleSets = null, IEnumerable<string>? propertyPaths = null)
    {
        var names = SnapshotRuleSets(ruleSets);
        var paths = propertyPaths?.ToArray();
        return new((validator, request, token) => paths is null
            ? validator.ValidateAsync(request, token, names)
            : validator.ValidateSelectedAsync(request, paths, token, names));
    }

    /// <summary>Creates a selection with typed caller data and explicit message culture.</summary>
    /// <typeparam name="TData">The caller data type.</typeparam>
    /// <param name="context">The context provided for this execution only.</param>
    /// <param name="ruleSets">Names to select; omitted or empty means the default chains.</param>
    /// <param name="propertyPaths">Paths to select; null means all paths in the selected chains.</param>
    /// <returns>The selection.</returns>
    public static ContractValidationSelection<TRequest> CreateWithContext<TData>(
        ContractValidationContext<TData> context,
        IEnumerable<string>? ruleSets = null,
        IEnumerable<string>? propertyPaths = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var names = SnapshotRuleSets(ruleSets);
        var paths = propertyPaths?.ToArray();
        return new((validator, request, token) => paths is null
            ? validator.ValidateAsyncWithContext(request, context, token, names)
            : validator.ValidateSelectedAsyncWithContext(request, paths, context, token, names));
    }

    internal ValueTask<Result<TRequest, ValidationErrors>> ValidateAsync(
        ContractValidator<TRequest> validator, TRequest request, CancellationToken token)
        => _validate(validator, request, token);

    private static string[] SnapshotRuleSets(IEnumerable<string>? ruleSets)
    {
        var snapshot = ruleSets?.ToArray() ?? [];
        foreach (var name in snapshot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        }

        return snapshot;
    }
}
