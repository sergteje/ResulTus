// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Union.SourceGenerators;

/// <summary>
/// Turns a <c>[Union]</c>-attributed declaration into a <see cref="UnionCandidate"/>: a model when
/// the shape is valid, or the diagnostics that explain why it is not.
/// </summary>
internal static class UnionExtraction
{
    public const string AttributeMetadataName = "ResulTus.Union.UnionAttribute";

    public const string PartialCode = "RESULTUNION001";
    public const string ShapeCode = "RESULTUNION002";
    public const string VariantsCode = "RESULTUNION003";
    public const string VariantCode = "RESULTUNION004";

    public static UnionCandidate? Extract(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol type
            || context.TargetNode is not TypeDeclarationSyntax syntax)
        {
            return null;
        }

        var location = syntax.Identifier.GetLocation();
        var problems = ImmutableArray.CreateBuilder<UnionProblem>();

        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            problems.Add(new UnionProblem(PartialCode, location, type.Name));
        }

        // Records are classes in Roslyn; a record struct has TypeKind.Struct and is rejected,
        // matching the generator scope: the generated layout stores one field per alternative.
        var validShape = type.TypeKind == TypeKind.Class && !type.IsStatic && !type.IsAbstract
            && type.TypeParameters.Length == 0 && type.ContainingType is null && !type.IsFileLocal;

        // A generated factory must instantiate the union, and its private constructor cannot
        // supply arbitrary primary-constructor arguments. Check every partial declaration.
        if (validShape)
        {
            foreach (var declaration in type.DeclaringSyntaxReferences)
            {
                if (declaration.GetSyntax(cancellationToken) is TypeDeclarationSyntax { ParameterList: not null })
                {
                    validShape = false;
                    break;
                }
            }
        }

        if (!validShape)
        {
            problems.Add(new UnionProblem(ShapeCode, location, type.Name));
        }

        var variants = ImmutableArray.CreateBuilder<UnionVariant>();
        if (validShape)
        {
            foreach (var nested in type.GetTypeMembers())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (nested.IsImplicitlyDeclared)
                {
                    continue;
                }

                var accessible = nested.DeclaredAccessibility == Accessibility.Public
                    || (type.DeclaredAccessibility == Accessibility.Internal
                        && nested.DeclaredAccessibility is Accessibility.Internal or Accessibility.ProtectedOrInternal);
                if (!accessible || nested.IsStatic || nested.TypeParameters.Length > 0
                    || nested.IsRefLikeType || nested.TypeKind == TypeKind.Interface
                    || SymbolEqualityComparer.Default.Equals(nested.BaseType, type))
                {
                    problems.Add(new UnionProblem(
                        VariantCode,
                        nested.Locations.Length > 0 ? nested.Locations[0] : location,
                        nested.ToDisplayString()));
                    continue;
                }

                variants.Add(new UnionVariant(
                    nested.Name,
                    nested.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    nested.IsValueType,
                    nested.Locations.Length > 0 ? nested.Locations[0] : location));
            }

            if (variants.Count < 2)
            {
                problems.Add(new UnionProblem(VariantsCode, location, type.Name));
            }
        }

        if (problems.Count > 0)
        {
            return new UnionCandidate(null, problems.ToImmutable());
        }

        var fullyQualified = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var qualifiedWithoutGlobal = fullyQualified.StartsWith("global::", StringComparison.Ordinal)
            ? fullyQualified.Substring("global::".Length)
            : fullyQualified;
        var lastSeparator = qualifiedWithoutGlobal.LastIndexOf('.');
        var ns = lastSeparator < 0 ? string.Empty : qualifiedWithoutGlobal.Substring(0, lastSeparator);
        // A contextual keyword can be legal in a qualified reference but invalid in a
        // declaration or constructor name (for example a type named @required).
        var typeName = SyntaxFacts.GetKeywordKind(type.Name) != SyntaxKind.None
            || SyntaxFacts.GetContextualKeywordKind(type.Name) != SyntaxKind.None
            ? "@" + type.Name
            : type.Name;
        var qualifiedTypeName = "global::" + (ns.Length == 0 ? string.Empty : ns + ".") + typeName;

        // C# escape markers belong in emitted identifiers, but not in Roslyn hint names.
        // An escaped name has the same semantic identity as the corresponding unescaped name.
        var hintName = qualifiedWithoutGlobal.Replace("@", string.Empty) + ".g.cs";

        var model = new UnionModel(
            ns,
            AccessibilityText(type.DeclaredAccessibility),
            typeName,
            qualifiedTypeName,
            type.IsRecord,
            type.IsSealed,
            hintName,
            variants.ToImmutable());

        return new UnionCandidate(model, ImmutableArray<UnionProblem>.Empty);
    }

    private static string AccessibilityText(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public ",
        Accessibility.Internal => "internal ",
        Accessibility.Private => "private ",
        Accessibility.Protected => "protected ",
        Accessibility.ProtectedOrInternal => "protected internal ",
        Accessibility.ProtectedAndInternal => "private protected ",
        _ => string.Empty,
    };
}
