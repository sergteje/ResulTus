// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>A deterministic, value-equatable set of marker identities for incremental models.</summary>
internal sealed class PipelineMarkers : IEquatable<PipelineMarkers>
{
    internal static readonly PipelineMarkers Empty = new(ImmutableArray<string>.Empty);
    private readonly ImmutableArray<string> _keys;

    private PipelineMarkers(ImmutableArray<string> keys) => _keys = keys;

    internal static PipelineMarkers From(SortedSet<string> keys)
        => keys.Count == 0 ? Empty : new PipelineMarkers(ImmutableArray.CreateRange(keys));

    internal bool IsEmpty => _keys.Length == 0;

    internal bool Overlaps(PipelineMarkers other)
    {
        // Both sets are ordinal-sorted by construction.
        var left = 0;
        var right = 0;
        while (left < _keys.Length && right < other._keys.Length)
        {
            var compare = StringComparer.Ordinal.Compare(_keys[left], other._keys[right]);
            if (compare == 0)
            {
                return true;
            }

            if (compare < 0)
            {
                left++;
            }
            else
            {
                right++;
            }
        }

        return false;
    }

    public bool Equals(PipelineMarkers? other)
    {
        if (other is null || _keys.Length != other._keys.Length)
        {
            return false;
        }

        for (var index = 0; index < _keys.Length; index++)
        {
            if (!StringComparer.Ordinal.Equals(_keys[index], other._keys[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as PipelineMarkers);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            foreach (var key in _keys)
            {
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(key);
            }

            return hash;
        }
    }
}

/// <summary>Opt-in compile-time filter for a behavior or decorator.</summary>
internal sealed record PipelineEligibility(PipelineMarkers Included, PipelineMarkers Excluded)
{
    internal static readonly PipelineEligibility All = new(PipelineMarkers.Empty, PipelineMarkers.Empty);

    internal bool Allows(PipelineMarkers request)
        => !Excluded.Overlaps(request) && (Included.IsEmpty || Included.Overlaps(request));
}

/// <summary>Extracts symbol-free filter facts; never inspects runtime types.</summary>
internal static class PipelineFilters
{
    internal static (PipelineEligibility? Eligibility, string? Error) Read(INamedTypeSymbol symbol)
    {
        SortedSet<string>? includes = null;
        SortedSet<string>? excludes = null;
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is not { Name: "PipelineFilterAttribute" } type
                || type.ContainingNamespace?.ToDisplayString() != "ResulTus.Mediator"
                || type.ContainingAssembly?.Name != "ResulTus.Mediator")
            {
                continue;
            }

            if (attribute.ConstructorArguments.Length != 2
                || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol marker
                || Key(marker) is not { } key
                || attribute.ConstructorArguments[1].Value is not bool include)
            {
                return (null, $"Pipeline filter on '{symbol.ToDisplayString()}' requires a non-generic named marker type and an inclusion flag.");
            }

            if (include)
            {
                (includes ??= new SortedSet<string>(StringComparer.Ordinal)).Add(key);
            }
            else
            {
                (excludes ??= new SortedSet<string>(StringComparer.Ordinal)).Add(key);
            }
        }

        if (includes is null && excludes is null)
        {
            return (null, null);
        }

        if (includes is not null && excludes is not null && includes.Overlaps(excludes))
        {
            return (null, $"Pipeline filter on '{symbol.ToDisplayString()}' both includes and excludes the same marker.");
        }

        return (new PipelineEligibility(
            includes is null ? PipelineMarkers.Empty : PipelineMarkers.From(includes),
            excludes is null ? PipelineMarkers.Empty : PipelineMarkers.From(excludes)), null);
    }

    internal static PipelineMarkers ReadRequest(ITypeSymbol symbol)
    {
        if (symbol is not INamedTypeSymbol request)
        {
            return PipelineMarkers.Empty;
        }

        var keys = new SortedSet<string>(StringComparer.Ordinal);
        for (var current = request; current is not null; current = current.BaseType)
        {
            Add(keys, current);
        }

        foreach (var iface in request.AllInterfaces)
        {
            Add(keys, iface);
        }

        // Match directly applied attributes by exact identity, not inherited attributes or
        // attribute base types. This does not depend on reflection or attribute constructors.
        foreach (var attribute in request.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeType)
            {
                Add(keys, attributeType);
            }
        }

        return PipelineMarkers.From(keys);
    }

    private static void Add(SortedSet<string> keys, INamedTypeSymbol type)
    {
        if (Key(type) is { } key)
        {
            keys.Add(key);
        }
    }

    private static string? Key(INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Error)
        {
            return null;
        }

        // Generic marker identity has additional closure/forwarding questions; do not silently
        // collapse constructed types into their definitions.
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.Arity != 0)
            {
                return null;
            }
        }

        return type.GetDocumentationCommentId() is { } id && type.ContainingAssembly is { } assembly
            ? assembly.Identity + "|" + id
            : null;
    }
}
