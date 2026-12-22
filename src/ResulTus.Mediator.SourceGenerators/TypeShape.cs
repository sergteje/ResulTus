// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// A symbol-free description of a type used to match an open generic behavior or decorator response
/// template against a handler's closed response type. Type parameters are represented by their
/// ordinal in the behavior's type parameter list; named types keep their definition and arguments.
/// </summary>
internal sealed class TypeShape : IEquatable<TypeShape>
{
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private TypeShape(
        int parameterIndex,
        string? definitionKey,
        string rendered,
        ImmutableArray<TypeShape> arguments)
    {
        ParameterIndex = parameterIndex;
        DefinitionKey = definitionKey;
        Rendered = rendered;
        Arguments = arguments;

        var hasParameters = parameterIndex >= 0;
        for (var index = 0; !hasParameters && index < arguments.Length; index++)
        {
            hasParameters = arguments[index].HasParameters;
        }

        HasParameters = hasParameters;
    }

    /// <summary>Gets the zero-based behavior type parameter index, or <c>-1</c> for a concrete type.</summary>
    internal int ParameterIndex { get; }

    /// <summary>Gets the fully qualified original definition for a named type, else <c>null</c>.</summary>
    internal string? DefinitionKey { get; }

    /// <summary>Gets the fully qualified rendered type.</summary>
    internal string Rendered { get; }

    /// <summary>Gets the generic type arguments, empty for a non-generic or parameter node.</summary>
    internal ImmutableArray<TypeShape> Arguments { get; }

    /// <summary>Gets a value indicating whether the shape contains at least one type parameter.</summary>
    internal bool HasParameters { get; }

    /// <summary>Creates a type-parameter shape.</summary>
    /// <param name="index">The zero-based parameter index.</param>
    /// <returns>The parameter shape.</returns>
    internal static TypeShape Parameter(int index) =>
        new(index, null, string.Empty, ImmutableArray<TypeShape>.Empty);

    /// <summary>Creates a shape from a Roslyn type symbol.</summary>
    /// <param name="symbol">The type symbol.</param>
    /// <param name="typeParameters">
    /// The behavior type parameters mapped to their ordinals, when reading a template; <c>null</c>
    /// for a closed handler response.
    /// </param>
    /// <returns>The shape.</returns>
    internal static TypeShape FromSymbol(
        ITypeSymbol symbol,
        IReadOnlyDictionary<ITypeParameterSymbol, int>? typeParameters = null)
    {
        if (symbol is ITypeParameterSymbol parameter
            && typeParameters is not null
            && typeParameters.TryGetValue(parameter, out var parameterIndex))
        {
            return Parameter(parameterIndex);
        }

        if (symbol is INamedTypeSymbol named)
        {
            var arguments = ImmutableArray.CreateBuilder<TypeShape>(named.TypeArguments.Length);
            foreach (var argument in named.TypeArguments)
            {
                arguments.Add(FromSymbol(argument, typeParameters));
            }

            return new TypeShape(
                -1,
                named.OriginalDefinition.ToDisplayString(TypeFormat),
                named.ToDisplayString(TypeFormat),
                arguments.ToImmutable());
        }

        return new TypeShape(-1, null, symbol.ToDisplayString(TypeFormat), ImmutableArray<TypeShape>.Empty);
    }

    /// <summary>Checks whether the shape contains a specific parameter index.</summary>
    /// <param name="parameterIndex">The parameter index to look for.</param>
    /// <returns><c>true</c> when the shape contains that parameter.</returns>
    internal bool ContainsParameter(int parameterIndex)
    {
        if (ParameterIndex == parameterIndex)
        {
            return true;
        }

        for (var index = 0; index < Arguments.Length; index++)
        {
            if (Arguments[index].ContainsParameter(parameterIndex))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Marks every parameter index used by the shape.</summary>
    /// <param name="used">The flags indexed by parameter ordinal.</param>
    internal void MarkParameters(bool[] used)
    {
        if (ParameterIndex >= 0)
        {
            if (ParameterIndex < used.Length)
            {
                used[ParameterIndex] = true;
            }

            return;
        }

        for (var index = 0; index < Arguments.Length; index++)
        {
            Arguments[index].MarkParameters(used);
        }
    }

    /// <summary>
    /// Unifies this shape (a behavior response template) with a closed target shape, binding each
    /// type parameter to the matched concrete shape.
    /// </summary>
    /// <param name="target">The closed handler response shape.</param>
    /// <param name="bindings">The bindings array indexed by parameter ordinal.</param>
    /// <returns><c>true</c> when the template matches the target.</returns>
    internal bool TryUnify(TypeShape target, TypeShape?[] bindings)
    {
        if (ParameterIndex >= 0)
        {
            if (ParameterIndex >= bindings.Length || target.HasParameters)
            {
                return false;
            }

            var existing = bindings[ParameterIndex];
            if (existing is null)
            {
                bindings[ParameterIndex] = target;
                return true;
            }

            return existing.Equals(target);
        }

        if (!HasParameters)
        {
            return Equals(target);
        }

        if (target.ParameterIndex >= 0
            || !string.Equals(DefinitionKey, target.DefinitionKey, StringComparison.Ordinal)
            || Arguments.Length != target.Arguments.Length)
        {
            return false;
        }

        for (var index = 0; index < Arguments.Length; index++)
        {
            if (!Arguments[index].TryUnify(target.Arguments[index], bindings))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public bool Equals(TypeShape? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null
            || ParameterIndex != other.ParameterIndex
            || !string.Equals(DefinitionKey, other.DefinitionKey, StringComparison.Ordinal)
            || !string.Equals(Rendered, other.Rendered, StringComparison.Ordinal)
            || Arguments.Length != other.Arguments.Length)
        {
            return false;
        }

        for (var index = 0; index < Arguments.Length; index++)
        {
            if (!Arguments[index].Equals(other.Arguments[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as TypeShape);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = ParameterIndex;
            hash = (hash * 397) ^ (DefinitionKey is null ? 0 : StringComparer.Ordinal.GetHashCode(DefinitionKey));
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Rendered);
            for (var index = 0; index < Arguments.Length; index++)
            {
                hash = (hash * 397) ^ Arguments[index].GetHashCode();
            }

            return hash;
        }
    }
}
