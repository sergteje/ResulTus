// Copyright (c) ResulTus. All rights reserved.

using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// Reads one type declaration and returns the mediator roles it plays, if any.
/// </summary>
internal static class MediatorExtraction
{
    private const string MediatorNamespace = "ResulTus.Mediator";

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static MediatorCandidate? Extract(
        GeneratorSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.Node is not TypeDeclarationSyntax declaration
            || declaration is InterfaceDeclarationSyntax
            || context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol symbol
            || symbol.TypeKind == TypeKind.Interface
            || symbol.TypeKind == TypeKind.Enum
            || symbol.TypeKind == TypeKind.Delegate)
        {
            return null;
        }

        var location = DiagnosticLocation.From(declaration.Identifier.GetLocation());
        RequestModel? request = null;
        HandlerModel? handler = null;
        BehaviorModel? behavior = null;
        UnsupportedModel? unsupported = null;

        foreach (var iface in symbol.AllInterfaces)
        {
            var definition = iface.OriginalDefinition;
            if (definition.ContainingNamespace?.ToDisplayString() != MediatorNamespace)
            {
                continue;
            }

            if (definition.Name == "IRequest" && definition.Arity == 1)
            {
                if (request is null && symbol.Arity == 0 && !ContainsTypeParameter(iface))
                {
                    request = new RequestModel(RenderType(symbol), symbol.ToDisplayString(), location);
                }
            }
            else if (definition.Name == "IRequestHandler" && definition.Arity == 2)
            {
                if (handler is null
                    && symbol.Arity == 0
                    && !symbol.IsAbstract
                    && !symbol.IsStatic
                    && iface.TypeArguments.Length == 2
                    && !ContainsTypeParameter(iface.TypeArguments[0])
                    && !ContainsTypeParameter(iface.TypeArguments[1]))
                {
                    var requestType = iface.TypeArguments[0];
                    var responseType = iface.TypeArguments[1];
                    handler = new HandlerModel(
                        RenderType(requestType),
                        requestType.ToDisplayString(),
                        RenderType(responseType),
                        RenderType(symbol),
                        symbol.ToDisplayString(),
                        location);
                }
                else if (unsupported is null
                    && symbol.Arity > 0
                    && !symbol.IsAbstract
                    && !symbol.IsStatic)
                {
                    unsupported = new UnsupportedModel(
                        $"The handler '{symbol.ToDisplayString()}' is generic; handlers must be closed non-generic types.",
                        location);
                }
            }
            else if (definition.Name == "IPipelineBehavior" && definition.Arity == 2)
            {
                if (behavior is null && !symbol.IsAbstract && !symbol.IsStatic && iface.TypeArguments.Length == 2)
                {
                    if (IsOpenBehavior(symbol, iface, out var openName))
                    {
                        behavior = new BehaviorModel(
                            true,
                            symbol.ToDisplayString(),
                            null,
                            null,
                            null,
                            openName,
                            ReadOrder(symbol),
                            location);
                    }
                    else if (symbol.Arity == 0
                        && !ContainsTypeParameter(iface.TypeArguments[0])
                        && !ContainsTypeParameter(iface.TypeArguments[1]))
                    {
                        behavior = new BehaviorModel(
                            false,
                            RenderType(symbol),
                            RenderType(iface.TypeArguments[0]),
                            RenderType(iface.TypeArguments[1]),
                            RenderType(symbol),
                            null,
                            ReadOrder(symbol),
                            location);
                    }
                    else if (unsupported is null
                        && (symbol.Arity > 0
                            || ContainsTypeParameter(iface.TypeArguments[0])
                            || ContainsTypeParameter(iface.TypeArguments[1])))
                    {
                        unsupported = new UnsupportedModel(
                            $"The pipeline behavior '{symbol.ToDisplayString()}' is not supported; a behavior must be a closed non-generic type or a top-level generic type whose two type parameters are used verbatim as (TRequest, TResponse).",
                            location);
                    }
                }
            }
        }

        return request is null && handler is null && behavior is null && unsupported is null
            ? null
            : new MediatorCandidate(request, handler, behavior, unsupported);
    }

    private static bool IsOpenBehavior(INamedTypeSymbol symbol, INamedTypeSymbol iface, out string openName)
    {
        openName = string.Empty;

        // Prototype scope: a top-level open behavior with exactly (TRequest, TResponse) closed
        // verbatim by the generated code.
        if (symbol.Arity != 2 || symbol.ContainingType is not null)
        {
            return false;
        }

        if (iface.TypeArguments[0] is not ITypeParameterSymbol first
            || iface.TypeArguments[1] is not ITypeParameterSymbol second
            || !SymbolEqualityComparer.Default.Equals(first, symbol.TypeParameters[0])
            || !SymbolEqualityComparer.Default.Equals(second, symbol.TypeParameters[1]))
        {
            return false;
        }

        openName = RenderUnbound(symbol);
        return true;
    }

    private static int ReadOrder(INamedTypeSymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is null
                || attributeClass.Name != "PipelineBehaviorAttribute"
                || attributeClass.Arity != 0
                || attributeClass.ContainingNamespace?.ToDisplayString() != MediatorNamespace)
            {
                continue;
            }

            if (attribute.ConstructorArguments.Length == 1
                && attribute.ConstructorArguments[0].Value is int order)
            {
                return order;
            }
        }

        return 0;
    }

    private static bool ContainsTypeParameter(ITypeSymbol type)
    {
        if (type is ITypeParameterSymbol)
        {
            return true;
        }

        if (type is IArrayTypeSymbol array)
        {
            return ContainsTypeParameter(array.ElementType);
        }

        if (type is INamedTypeSymbol named)
        {
            foreach (var argument in named.TypeArguments)
            {
                if (ContainsTypeParameter(argument))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string RenderType(ITypeSymbol symbol) => symbol.ToDisplayString(TypeFormat);

    private static string RenderUnbound(INamedTypeSymbol symbol)
    {
        var containingNamespace = symbol.ContainingNamespace;
        var prefix = containingNamespace is null || containingNamespace.IsGlobalNamespace
            ? string.Empty
            : containingNamespace.ToDisplayString() + ".";
        return "global::" + prefix + symbol.Name;
    }
}
