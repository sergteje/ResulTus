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

    private static readonly SymbolDisplayFormat ConstraintFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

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
            && !type.TypeParameters.Any(static parameter => parameter.AllowsRefLikeType)
            && type.ContainingType is null && !type.IsFileLocal;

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

        var typeName = EscapeIdentifier(type.Name);
        var typeParameters = type.Arity == 0
            ? string.Empty
            : "<" + string.Join(", ", type.TypeParameters.Select(static parameter => EscapeIdentifier(parameter.Name))) + ">";
        var declarationName = typeName + typeParameters;
        var genericNamespace = NamespaceName(type.ContainingNamespace, escape: true);
        var genericSelf = "global::" + (genericNamespace.Length == 0 ? string.Empty : genericNamespace + ".") + declarationName;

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
                    type.Arity == 0
                        ? nested.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                        : genericSelf + "." + EscapeIdentifier(nested.Name),
                    nested.IsValueType,
                    nested.Locations.Length > 0 ? nested.Locations[0] : location));
            }

            if (variants.Count < 2)
            {
                problems.Add(new UnionProblem(VariantsCode, location, type.Name));
            }
        }

        // Public generated members cannot be renamed to avoid collisions. Reject their names
        // as type parameters rather than emitting malformed C#; Match's own type parameter is
        // different and can be renamed without changing its public signature.
        if (validShape && type.TypeParameters.Any(parameter => HasGeneratedNameCollision(parameter.Name, variants)))
        {
            problems.Add(new UnionProblem(ShapeCode, location, type.Name));
        }

        if (problems.Count > 0)
        {
            return new UnionCandidate(null, problems.ToImmutable());
        }

        // Keep the emitted declaration and hint of existing nongeneric unions unchanged.
        var fullyQualified = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var qualifiedWithoutGlobal = fullyQualified.StartsWith("global::", StringComparison.Ordinal)
            ? fullyQualified.Substring("global::".Length)
            : fullyQualified;
        var lastSeparator = qualifiedWithoutGlobal.LastIndexOf('.');
        var ns = type.Arity == 0
            ? lastSeparator < 0 ? string.Empty : qualifiedWithoutGlobal.Substring(0, lastSeparator)
            : genericNamespace;
        var qualifiedTypeName = type.Arity == 0
            ? "global::" + (ns.Length == 0 ? string.Empty : ns + ".") + typeName
            : genericSelf;

        // A metadata arity is distinct from a nongeneric name and safe for Roslyn's hint path.
        var metadataNamespace = NamespaceName(type.ContainingNamespace, escape: false);
        var hintName = type.Arity == 0
            ? qualifiedWithoutGlobal.Replace("@", string.Empty) + ".g.cs"
            : (metadataNamespace.Length == 0 ? string.Empty : metadataNamespace + ".")
                + type.MetadataName.Replace('`', '.') + ".g.cs";

        var matchResultName = "TResult";
        while (type.TypeParameters.Any(parameter => parameter.Name == matchResultName))
        {
            matchResultName += "_";
        }

        var model = new UnionModel(
            ns,
            AccessibilityText(type.DeclaredAccessibility),
            typeName,
            declarationName,
            TypeConstraints(type),
            matchResultName,
            qualifiedTypeName,
            type.IsRecord,
            type.IsSealed,
            hintName,
            variants.ToImmutable());

        return new UnionCandidate(model, ImmutableArray<UnionProblem>.Empty);
    }

    private static string EscapeIdentifier(string name)
        => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None
            || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None
            ? "@" + name
            : name;

    private static string NamespaceName(INamespaceSymbol symbol, bool escape)
    {
        if (symbol.IsGlobalNamespace)
        {
            return string.Empty;
        }

        var parent = NamespaceName(symbol.ContainingNamespace!, escape);
        var name = escape ? EscapeIdentifier(symbol.Name) : symbol.MetadataName;
        return parent.Length == 0 ? name : parent + "." + name;
    }

    private static bool HasGeneratedNameCollision(string name, ImmutableArray<UnionVariant>.Builder variants)
    {
        if (name is "_tag" or "tag" or "Match" or "Equals" or "GetHashCode" or "value"
            or "other" or "obj" or "left" or "right")
        {
            return true;
        }

        for (var index = 0; index < variants.Count; index++)
        {
            var variant = variants[index].Name;
            if (name == "_case" + index || name == "case" + index || name == "From" + variant
                || name == "Is" + variant || name == "TryGet" + variant || name == "on" + variant)
            {
                return true;
            }
        }

        return false;
    }

    private static string TypeConstraints(INamedTypeSymbol type)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var parameter in type.TypeParameters)
        {
            var constraints = new List<string>();
            if (parameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("unmanaged");
            }
            else if (parameter.HasValueTypeConstraint)
            {
                constraints.Add("struct");
            }
            else if (parameter.HasReferenceTypeConstraint)
            {
                constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
            }
            else if (parameter.HasNotNullConstraint)
            {
                constraints.Add("notnull");
            }

            for (var index = 0; index < parameter.ConstraintTypes.Length; index++)
            {
                var constraint = parameter.ConstraintTypes[index]
                    .WithNullableAnnotation(parameter.ConstraintNullableAnnotations[index]);
                constraints.Add(string.Concat(constraint.ToDisplayParts(ConstraintFormat).Select(static part =>
                    part.Kind == SymbolDisplayPartKind.TypeParameterName
                        ? EscapeIdentifier(part.Symbol!.Name)
                        : part.ToString())));
            }

            if (parameter.HasConstructorConstraint && !parameter.HasValueTypeConstraint && !parameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("new()");
            }

            if (constraints.Count > 0)
            {
                builder.Append("    where ").Append(EscapeIdentifier(parameter.Name)).Append(" : ")
                    .Append(string.Join(", ", constraints)).Append('\n');
            }
        }

        return builder.ToString();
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
