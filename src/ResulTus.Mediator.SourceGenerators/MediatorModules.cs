// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>Assembly-level, immutable compile-time selection of marked components.</summary>
internal sealed record ModuleSelection(
    bool Enabled,
    ImmutableHashSet<string> Included,
    ImmutableHashSet<string> Excluded,
    ImmutableArray<string> Errors)
{
    internal bool IsActive(string? key)
        => !Enabled || key is null || (!Excluded.Contains(key) && (Included.Count == 0 || Included.Contains(key)));
}

/// <summary>Reads typed module marker metadata without loading any consumer assembly.</summary>
internal static class MediatorModules
{
    private const string NamespaceName = "ResulTus.Mediator";

    internal static ModuleSelection ReadSelection(Compilation compilation)
    {
        var included = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var excluded = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var errors = ImmutableArray.CreateBuilder<string>();
        var enabled = false;

        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (!IsMediatorAttribute(attribute, "MediatorModuleSelectionAttribute"))
            {
                continue;
            }

            enabled = true;
            if (ReadMarker(attribute) is not { } marker
                || attribute.ConstructorArguments.Length != 2
                || attribute.ConstructorArguments[1].Value is not bool include)
            {
                errors.Add("MediatorModuleSelection requires a non-generic named marker type and a valid inclusion flag.");
                continue;
            }

            (include ? included : excluded).Add(marker);
        }

        foreach (var key in included.Where(excluded.Contains).OrderBy(key => key, StringComparer.Ordinal))
        {
            errors.Add("The mediator module '" + key + "' is both included and excluded.");
        }

        return new ModuleSelection(enabled, included.ToImmutable(), excluded.ToImmutable(), errors.ToImmutable());
    }

    internal static (string? Key, string? Error) ReadMembership(INamedTypeSymbol symbol)
    {
        // A type can override its assembly's default. No inheritance from base classes or containers.
        var marker = symbol.GetAttributes().FirstOrDefault(attribute => IsMediatorAttribute(attribute, "MediatorModuleAttribute"))
            ?? symbol.ContainingAssembly?.GetAttributes().FirstOrDefault(attribute => IsMediatorAttribute(attribute, "MediatorModuleAttribute"));

        if (marker is null)
        {
            return (null, null);
        }

        var key = ReadMarker(marker);
        return key is null
            ? (null, "'" + symbol.ToDisplayString() + "' has an invalid MediatorModule marker; use a non-generic named type.")
            : (key, null);
    }

    private static bool IsMediatorAttribute(AttributeData attribute, string name)
        => attribute.AttributeClass is { } type
            && type.Name == name
            && type.ContainingNamespace?.ToDisplayString() == NamespaceName
            && type.ContainingAssembly?.Name == NamespaceName;

    private static string? ReadMarker(AttributeData attribute)
    {
        if (attribute.ConstructorArguments.Length == 0
            || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol type
            || type.TypeKind == TypeKind.Error)
        {
            return null;
        }

        // Restrict the initial shape to ordinary named marker types: this also rejects generic
        // nesting, unbound generics and complex generic argument identity across assemblies.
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
