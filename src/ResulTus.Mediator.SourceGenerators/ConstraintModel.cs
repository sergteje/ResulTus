// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// What a closed handler type says about itself, in a symbol-free form used to evaluate generic
/// constraints while closing an open behavior or decorator.
/// </summary>
internal sealed class TypeFact : IEquatable<TypeFact>
{
    internal TypeFact(
        string key,
        bool isReferenceType,
        bool isValueType,
        bool isNullableValueType,
        bool isNullableReferenceType,
        bool isUnmanaged,
        bool hasPublicParameterlessConstructor,
        ImmutableArray<string> supertypes)
    {
        Key = key;
        IsReferenceType = isReferenceType;
        IsValueType = isValueType;
        IsNullableValueType = isNullableValueType;
        IsNullableReferenceType = isNullableReferenceType;
        IsUnmanaged = isUnmanaged;
        HasPublicParameterlessConstructor = hasPublicParameterlessConstructor;
        Supertypes = supertypes;
    }

    internal string Key { get; }

    internal bool IsReferenceType { get; }

    internal bool IsValueType { get; }

    internal bool IsNullableValueType { get; }

    internal bool IsNullableReferenceType { get; }

    internal bool IsUnmanaged { get; }

    internal bool HasPublicParameterlessConstructor { get; }

    internal ImmutableArray<string> Supertypes { get; }

    internal bool HasSupertype(string rendered)
    {
        for (var index = 0; index < Supertypes.Length; index++)
        {
            if (string.Equals(Supertypes[index], rendered, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public bool Equals(TypeFact? other)
    {
        if (other is null)
        {
            return false;
        }

        if (Supertypes.Length != other.Supertypes.Length)
        {
            return false;
        }

        for (var index = 0; index < Supertypes.Length; index++)
        {
            if (!string.Equals(Supertypes[index], other.Supertypes[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return string.Equals(Key, other.Key, StringComparison.Ordinal)
            && IsReferenceType == other.IsReferenceType
            && IsValueType == other.IsValueType
            && IsNullableValueType == other.IsNullableValueType
            && IsNullableReferenceType == other.IsNullableReferenceType
            && IsUnmanaged == other.IsUnmanaged
            && HasPublicParameterlessConstructor == other.HasPublicParameterlessConstructor;
    }

    public override bool Equals(object? obj) => Equals(obj as TypeFact);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = StringComparer.Ordinal.GetHashCode(Key);
            hash = (hash * 397) ^ IsReferenceType.GetHashCode();
            hash = (hash * 397) ^ IsValueType.GetHashCode();
            hash = (hash * 397) ^ IsNullableValueType.GetHashCode();
            hash = (hash * 397) ^ IsNullableReferenceType.GetHashCode();
            hash = (hash * 397) ^ IsUnmanaged.GetHashCode();
            hash = (hash * 397) ^ HasPublicParameterlessConstructor.GetHashCode();
            for (var index = 0; index < Supertypes.Length; index++)
            {
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Supertypes[index]);
            }

            return hash;
        }
    }
}

/// <summary>The facts collected for one handler's request and response type trees.</summary>
internal sealed class FactSet : IEquatable<FactSet>
{
    internal static readonly FactSet Empty = new(ImmutableArray<TypeFact>.Empty);

    internal FactSet(ImmutableArray<TypeFact> items) => Items = items;

    internal ImmutableArray<TypeFact> Items { get; }

    internal TypeFact? Find(string key)
    {
        for (var index = 0; index < Items.Length; index++)
        {
            if (string.Equals(Items[index].Key, key, StringComparison.Ordinal))
            {
                return Items[index];
            }
        }

        return null;
    }

    public bool Equals(FactSet? other)
    {
        if (other is null || Items.Length != other.Items.Length)
        {
            return false;
        }

        for (var index = 0; index < Items.Length; index++)
        {
            if (!Items[index].Equals(other.Items[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as FactSet);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            for (var index = 0; index < Items.Length; index++)
            {
                hash = (hash * 397) ^ Items[index].GetHashCode();
            }

            return hash;
        }
    }
}

/// <summary>
/// A constraint type written as a template over the behavior's type parameters, so it can be
/// rendered against a handler's closed type arguments.
/// </summary>
internal sealed class ConstraintShape : IEquatable<ConstraintShape>
{
    private static readonly SymbolDisplayFormat DefinitionFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithGenericsOptions(SymbolDisplayGenericsOptions.None)
        .WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private ConstraintShape(
        int parameterIndex,
        string? definitionName,
        ImmutableArray<ConstraintShape> arguments,
        ConstraintShape? elementType)
    {
        ParameterIndex = parameterIndex;
        DefinitionName = definitionName;
        Arguments = arguments;
        ElementType = elementType;
    }

    internal int ParameterIndex { get; }

    internal string? DefinitionName { get; }

    internal ImmutableArray<ConstraintShape> Arguments { get; }

    internal ConstraintShape? ElementType { get; }

    internal static ConstraintShape Parameter(int index) =>
        new(index, null, ImmutableArray<ConstraintShape>.Empty, null);

    internal static ConstraintShape FromSymbol(
        ITypeSymbol type,
        IReadOnlyDictionary<ITypeParameterSymbol, int> parameters)
    {
        if (type is ITypeParameterSymbol typeParameter)
        {
            return parameters.TryGetValue(typeParameter, out var index) ? Parameter(index) : Parameter(-1);
        }

        if (type is IArrayTypeSymbol array)
        {
            return new ConstraintShape(-1, null, ImmutableArray<ConstraintShape>.Empty, FromSymbol(array.ElementType, parameters));
        }

        if (type is INamedTypeSymbol named)
        {
            var arguments = ImmutableArray.CreateBuilder<ConstraintShape>(named.TypeArguments.Length);
            foreach (var argument in named.TypeArguments)
            {
                arguments.Add(FromSymbol(argument, parameters));
            }

            return new ConstraintShape(
                -1,
                named.OriginalDefinition.ToDisplayString(DefinitionFormat),
                arguments.ToImmutable(),
                null);
        }

        return Parameter(-1);
    }

    internal string Render(string[] bindings)
    {
        if (ElementType is not null)
        {
            return ElementType.Render(bindings) + "[]";
        }

        if (ParameterIndex >= 0)
        {
            return ParameterIndex < bindings.Length ? bindings[ParameterIndex] : "?";
        }

        if (DefinitionName is null)
        {
            return "?";
        }

        if (Arguments.Length == 0)
        {
            return DefinitionName;
        }

        var builder = new System.Text.StringBuilder(DefinitionName);
        builder.Append('<');
        for (var index = 0; index < Arguments.Length; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            builder.Append(Arguments[index].Render(bindings));
        }

        builder.Append('>');
        return builder.ToString();
    }

    public bool Equals(ConstraintShape? other)
    {
        if (other is null
            || ParameterIndex != other.ParameterIndex
            || !string.Equals(DefinitionName, other.DefinitionName, StringComparison.Ordinal)
            || Arguments.Length != other.Arguments.Length)
        {
            return false;
        }

        if (!Equals(ElementType, other.ElementType))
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

    public override bool Equals(object? obj) => Equals(obj as ConstraintShape);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = ParameterIndex;
            hash = (hash * 397) ^ (DefinitionName is null ? 0 : StringComparer.Ordinal.GetHashCode(DefinitionName));
            hash = (hash * 397) ^ (ElementType is null ? 0 : ElementType.GetHashCode());
            for (var index = 0; index < Arguments.Length; index++)
            {
                hash = (hash * 397) ^ Arguments[index].GetHashCode();
            }

            return hash;
        }
    }
}

/// <summary>The constraints on one type parameter of an open behavior or decorator.</summary>
internal sealed class ParameterConstraint : IEquatable<ParameterConstraint>
{
    internal ParameterConstraint(
        int index,
        bool hasReferenceTypeConstraint,
        bool hasValueTypeConstraint,
        bool hasNotNullConstraint,
        bool hasUnmanagedTypeConstraint,
        bool hasConstructorConstraint,
        ImmutableArray<ConstraintShape> constraintTypes)
    {
        Index = index;
        HasReferenceTypeConstraint = hasReferenceTypeConstraint;
        HasValueTypeConstraint = hasValueTypeConstraint;
        HasNotNullConstraint = hasNotNullConstraint;
        HasUnmanagedTypeConstraint = hasUnmanagedTypeConstraint;
        HasConstructorConstraint = hasConstructorConstraint;
        ConstraintTypes = constraintTypes;
    }

    internal int Index { get; }

    internal bool HasReferenceTypeConstraint { get; }

    internal bool HasValueTypeConstraint { get; }

    internal bool HasNotNullConstraint { get; }

    internal bool HasUnmanagedTypeConstraint { get; }

    internal bool HasConstructorConstraint { get; }

    internal ImmutableArray<ConstraintShape> ConstraintTypes { get; }

    internal bool HasAny => HasReferenceTypeConstraint
        || HasValueTypeConstraint
        || HasNotNullConstraint
        || HasUnmanagedTypeConstraint
        || HasConstructorConstraint
        || ConstraintTypes.Length > 0;

    internal bool IsSatisfiedBy(TypeFact fact, string[] arguments)
    {
        if (HasReferenceTypeConstraint && !fact.IsReferenceType)
        {
            return false;
        }

        if (HasValueTypeConstraint && (!fact.IsValueType || fact.IsNullableValueType))
        {
            return false;
        }

        if (HasNotNullConstraint
            && ((!fact.IsValueType || fact.IsNullableValueType) && (!fact.IsReferenceType || fact.IsNullableReferenceType)))
        {
            return false;
        }

        if (HasUnmanagedTypeConstraint && (!fact.IsUnmanaged || fact.IsNullableValueType))
        {
            return false;
        }

        if (HasConstructorConstraint
            && !fact.IsValueType
            && !fact.HasPublicParameterlessConstructor)
        {
            return false;
        }

        for (var index = 0; index < ConstraintTypes.Length; index++)
        {
            if (!fact.HasSupertype(ConstraintTypes[index].Render(arguments)))
            {
                return false;
            }
        }

        return true;
    }

    public bool Equals(ParameterConstraint? other)
    {
        if (other is null
            || Index != other.Index
            || HasReferenceTypeConstraint != other.HasReferenceTypeConstraint
            || HasValueTypeConstraint != other.HasValueTypeConstraint
            || HasNotNullConstraint != other.HasNotNullConstraint
            || HasUnmanagedTypeConstraint != other.HasUnmanagedTypeConstraint
            || HasConstructorConstraint != other.HasConstructorConstraint
            || ConstraintTypes.Length != other.ConstraintTypes.Length)
        {
            return false;
        }

        for (var index = 0; index < ConstraintTypes.Length; index++)
        {
            if (!ConstraintTypes[index].Equals(other.ConstraintTypes[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as ParameterConstraint);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Index;
            hash = (hash * 397) ^ HasReferenceTypeConstraint.GetHashCode();
            hash = (hash * 397) ^ HasValueTypeConstraint.GetHashCode();
            hash = (hash * 397) ^ HasNotNullConstraint.GetHashCode();
            hash = (hash * 397) ^ HasUnmanagedTypeConstraint.GetHashCode();
            hash = (hash * 397) ^ HasConstructorConstraint.GetHashCode();
            for (var index = 0; index < ConstraintTypes.Length; index++)
            {
                hash = (hash * 397) ^ ConstraintTypes[index].GetHashCode();
            }

            return hash;
        }
    }
}

/// <summary>The constraints of every type parameter on an open behavior or decorator.</summary>
internal sealed class BehaviorConstraints : IEquatable<BehaviorConstraints>
{
    internal static readonly BehaviorConstraints None = new(ImmutableArray<ParameterConstraint>.Empty);

    internal BehaviorConstraints(ImmutableArray<ParameterConstraint> parameters) => Parameters = parameters;

    internal ImmutableArray<ParameterConstraint> Parameters { get; }

    internal bool IsSatisfiedBy(FactSet facts, string[] arguments)
    {
        for (var index = 0; index < Parameters.Length; index++)
        {
            var parameter = Parameters[index];
            if (parameter.Index >= arguments.Length)
            {
                return false;
            }

            var fact = facts.Find(arguments[parameter.Index]);
            if (fact is null || !parameter.IsSatisfiedBy(fact, arguments))
            {
                return false;
            }
        }

        return true;
    }

    public bool Equals(BehaviorConstraints? other)
    {
        if (other is null || Parameters.Length != other.Parameters.Length)
        {
            return false;
        }

        for (var index = 0; index < Parameters.Length; index++)
        {
            if (!Parameters[index].Equals(other.Parameters[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as BehaviorConstraints);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 23;
            for (var index = 0; index < Parameters.Length; index++)
            {
                hash = (hash * 397) ^ Parameters[index].GetHashCode();
            }

            return hash;
        }
    }
}

/// <summary>Collects <see cref="TypeFact"/> values for a handler's request and response types.</summary>
internal static class ConstraintFacts
{
    private static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static FactSet Build(ITypeSymbol requestType, ITypeSymbol responseType)
    {
        var map = new Dictionary<string, TypeFact>(StringComparer.Ordinal);
        AddFacts(requestType, map);
        AddFacts(responseType, map);

        var items = new List<TypeFact>(map.Values);
        items.Sort(static (left, right) => string.CompareOrdinal(left.Key, right.Key));
        return new FactSet(ImmutableArray.CreateRange(items));
    }

    internal static BehaviorConstraints BuildConstraints(
        INamedTypeSymbol symbol,
        IReadOnlyDictionary<ITypeParameterSymbol, int> parameters)
    {
        var list = ImmutableArray.CreateBuilder<ParameterConstraint>();
        for (var index = 0; index < symbol.TypeParameters.Length; index++)
        {
            var parameter = symbol.TypeParameters[index];
            var constraintTypes = ImmutableArray.CreateBuilder<ConstraintShape>(parameter.ConstraintTypes.Length);
            foreach (var constraintType in parameter.ConstraintTypes)
            {
                constraintTypes.Add(ConstraintShape.FromSymbol(constraintType, parameters));
            }

            var constraint = new ParameterConstraint(
                index,
                parameter.HasReferenceTypeConstraint,
                parameter.HasValueTypeConstraint,
                parameter.HasNotNullConstraint,
                parameter.HasUnmanagedTypeConstraint,
                parameter.HasConstructorConstraint,
                constraintTypes.ToImmutable());

            if (constraint.HasAny)
            {
                list.Add(constraint);
            }
        }

        return list.Count == 0 ? BehaviorConstraints.None : new BehaviorConstraints(list.ToImmutable());
    }

    private static void AddFacts(ITypeSymbol type, Dictionary<string, TypeFact> map)
    {
        if (type is ITypeParameterSymbol)
        {
            return;
        }

        var key = type.ToDisplayString(Format);
        if (map.ContainsKey(key))
        {
            return;
        }

        var isNullableValueType = type is INamedTypeSymbol nullableNamed
            && nullableNamed.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        var isNullableReferenceType = type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;
        var hasPublicParameterlessConstructor = type is INamedTypeSymbol constructed
            && (constructed.IsValueType || HasPublicParameterlessConstructor(constructed));

        var supertypes = new List<string> { key };
        if (type is INamedTypeSymbol named)
        {
            foreach (var iface in named.AllInterfaces)
            {
                AddUnique(supertypes, iface.ToDisplayString(Format));
            }

            for (var baseType = named.BaseType; baseType is not null; baseType = baseType.BaseType)
            {
                AddUnique(supertypes, baseType.ToDisplayString(Format));
            }
        }

        supertypes.Sort(StringComparer.Ordinal);
        map.Add(
            key,
            new TypeFact(
                key,
                type.IsReferenceType,
                type.IsValueType,
                isNullableValueType,
                isNullableReferenceType,
                type.IsUnmanagedType,
                hasPublicParameterlessConstructor,
                ImmutableArray.CreateRange(supertypes)));

        if (type is INamedTypeSymbol withArguments)
        {
            foreach (var argument in withArguments.TypeArguments)
            {
                AddFacts(argument, map);
            }
        }
        else if (type is IArrayTypeSymbol array)
        {
            AddFacts(array.ElementType, map);
        }
    }

    private static bool HasPublicParameterlessConstructor(INamedTypeSymbol symbol)
    {
        foreach (var constructor in symbol.InstanceConstructors)
        {
            if (constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public)
            {
                return true;
            }
        }

        return false;
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (!values.Contains(value))
        {
            values.Add(value);
        }
    }
}
