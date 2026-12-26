// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// Reads type declarations from source and from referenced assemblies and returns the mediator
/// roles they play, if any.
/// </summary>
internal static class MediatorExtraction
{
    // A derived class has more base classes than its ancestors. Among interfaces,
    // a derived interface also has more inherited interfaces than its parents.
    private static int Specificity(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Interface)
        {
            return int.MinValue + type.AllInterfaces.Length;
        }

        var depth = 0;
        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            depth++;
        }

        return depth;
    }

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
            || context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol symbol)
        {
            return null;
        }

        return ExtractSymbol(
            symbol,
            declaration.Identifier.GetLocation(),
            includeRequest: true,
            includeUnsupported: true,
            requirePublic: false);
    }

    internal static MediatorCandidate? ExtractSymbol(
        INamedTypeSymbol symbol,
        Location location,
        bool includeRequest,
        bool includeUnsupported,
        bool requirePublic)
    {
        if (symbol.TypeKind == TypeKind.Interface
            || symbol.TypeKind == TypeKind.Enum
            || symbol.TypeKind == TypeKind.Delegate
            || (requirePublic && !IsPubliclyAccessible(symbol)))
        {
            return null;
        }

        var diagnosticLocation = DiagnosticLocation.From(location);
        RequestModel? request = null;
        HandlerModel? handler = null;
        BehaviorModel? behavior = null;
        BehaviorModel? decorator = null;
        NotificationModel? notification = null;
        NotificationHandlerModel? notificationHandler = null;
        StreamRequestModel? streamRequest = null;
        StreamHandlerModel? streamHandler = null;
        BehaviorModel? streamBehavior = null;
        var sawStreamBehavior = false;
        UnsupportedModel? unsupported = null;
        var sawBehavior = false;
        var sawDecorator = false;

        foreach (var iface in symbol.AllInterfaces)
        {
            var definition = iface.OriginalDefinition;
            if (definition.ContainingNamespace?.ToDisplayString() != MediatorNamespace)
            {
                continue;
            }

            if ((definition.Name == "IRequestHandler" && definition.Arity == 2 && handler is not null)
                || (definition.Name == "INotificationHandler" && definition.Arity == 1 && notificationHandler is not null)
                || (definition.Name == "IStreamRequestHandler" && definition.Arity == 2 && streamHandler is not null))
            {
                unsupported ??= new UnsupportedModel(
                    $"'{symbol.ToDisplayString()}' implements multiple {definition.Name} interfaces. Use a separate handler class per message.",
                    diagnosticLocation);
                continue;
            }

            if (definition.Name == "IRequest" && definition.Arity == 1)
            {
                if (includeRequest && request is null && symbol.Arity == 0 && !ContainsTypeParameter(iface))
                {
                    request = new RequestModel(RenderType(symbol), symbol.ToDisplayString(), diagnosticLocation);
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
                        TypeShape.FromSymbol(responseType),
                        ConstraintFacts.Build(requestType, responseType),
                        RenderType(symbol),
                        symbol.ToDisplayString(),
                        diagnosticLocation)
                    {
                        Specificity = Specificity(requestType),
                        RequestMarkers = PipelineFilters.ReadRequest(requestType),
                    };
                }
                else if (includeUnsupported
                    && unsupported is null
                    && symbol.Arity > 0
                    && !symbol.IsAbstract
                    && !symbol.IsStatic)
                {
                    unsupported = new UnsupportedModel(
                        $"The handler '{symbol.ToDisplayString()}' is generic; handlers must be closed non-generic types.",
                        diagnosticLocation);
                }
            }
            else if (definition.Name == "INotification" && definition.Arity == 0)
            {
                if (includeRequest && notification is null && symbol.Arity == 0)
                {
                    notification = new NotificationModel(RenderType(symbol), symbol.ToDisplayString(), diagnosticLocation) { Specificity = Specificity(symbol) };
                }
            }
            else if (definition.Name == "INotificationHandler" && definition.Arity == 1)
            {
                if (notificationHandler is null
                    && symbol.Arity == 0
                    && !symbol.IsAbstract
                    && !symbol.IsStatic
                    && iface.TypeArguments.Length == 1
                    && !ContainsTypeParameter(iface.TypeArguments[0]))
                {
                    var notificationType = iface.TypeArguments[0];
                    notificationHandler = new NotificationHandlerModel(
                        RenderType(notificationType),
                        RenderType(symbol),
                        symbol.ToDisplayString(),
                        diagnosticLocation) { Specificity = Specificity(notificationType) };
                }
                else if (includeUnsupported && unsupported is null && symbol.Arity > 0 && !symbol.IsAbstract && !symbol.IsStatic)
                {
                    unsupported = new UnsupportedModel(
                        $"The notification handler '{symbol.ToDisplayString()}' is generic; handlers must be closed non-generic types.",
                        diagnosticLocation);
                }
            }
            else if (definition.Name == "IStreamRequest" && definition.Arity == 1)
            {
                if (includeRequest && streamRequest is null && symbol.Arity == 0 && !ContainsTypeParameter(iface))
                {
                    streamRequest = new StreamRequestModel(RenderType(symbol), symbol.ToDisplayString(), diagnosticLocation);
                }
            }
            else if (definition.Name == "IStreamRequestHandler" && definition.Arity == 2)
            {
                if (streamHandler is null
                    && symbol.Arity == 0
                    && !symbol.IsAbstract
                    && !symbol.IsStatic
                    && iface.TypeArguments.Length == 2
                    && !ContainsTypeParameter(iface.TypeArguments[0])
                    && !ContainsTypeParameter(iface.TypeArguments[1]))
                {
                    var requestType = iface.TypeArguments[0];
                    var responseType = iface.TypeArguments[1];
                    streamHandler = new StreamHandlerModel(
                        RenderType(requestType),
                        requestType.ToDisplayString(),
                        RenderType(responseType),
                        TypeShape.FromSymbol(responseType),
                        ConstraintFacts.Build(requestType, responseType),
                        RenderType(symbol),
                        symbol.ToDisplayString(),
                        diagnosticLocation)
                    {
                        Specificity = Specificity(requestType),
                        RequestMarkers = PipelineFilters.ReadRequest(requestType),
                    };
                }
            }
            else if (definition.Name == "IHandlerDecorator" && definition.Arity == 2)
            {
                if (HasAttribute(symbol, "HandlerDecoratorAttribute") && !symbol.IsAbstract && !symbol.IsStatic && iface.TypeArguments.Length == 2)
                {
                    // Check each opted-in interface, including metadata candidates and unsupported
                    // open shapes. Keeping only the first pair could silently omit a decorator.
                    if (sawDecorator)
                    {
                        unsupported ??= new UnsupportedModel(
                            $"'{symbol.ToDisplayString()}' implements multiple IHandlerDecorator interfaces. Use a separate decorator class per request/response pair.",
                            diagnosticLocation);
                        decorator = null;
                        continue;
                    }

                    sawDecorator = true;
                    if (symbol.Arity > 0)
                    {
                        if (TryReadOpenPattern(symbol, iface, out var responseTemplate, out var arity, out var constraints))
                        {
                            decorator = new BehaviorModel(
                                true,
                                symbol.ToDisplayString(),
                                null,
                                null,
                                null,
                                RenderUnbound(symbol),
                                arity,
                                responseTemplate,
                                constraints,
                                ReadOrder(symbol, "HandlerDecoratorAttribute"),
                                diagnosticLocation);
                        }
                        else if (includeUnsupported && unsupported is null)
                        {
                            unsupported = new UnsupportedModel(
                                $"The handler decorator '{symbol.ToDisplayString()}' is not supported; a decorator must be a closed non-generic type or a top-level generic type whose first type parameter is the request and whose response type is built from the remaining type parameters (for example (TRequest, TResponse) or Result<TSuccess, TError>).",
                                diagnosticLocation);
                        }
                    }
                    else if (!ContainsTypeParameter(iface.TypeArguments[0])
                        && !ContainsTypeParameter(iface.TypeArguments[1]))
                    {
                        decorator = new BehaviorModel(
                            false,
                            RenderType(symbol),
                            RenderType(iface.TypeArguments[0]),
                            RenderType(iface.TypeArguments[1]),
                            RenderType(symbol),
                            null,
                            0,
                            null,
                            BehaviorConstraints.None,
                            ReadOrder(symbol, "HandlerDecoratorAttribute"),
                            diagnosticLocation);
                    }
                    else if (includeUnsupported && unsupported is null)
                    {
                        unsupported = new UnsupportedModel(
                            $"The handler decorator '{symbol.ToDisplayString()}' is not supported; a decorator must be a closed non-generic type or a top-level generic type whose first type parameter is the request and whose response type is built from the remaining type parameters (for example (TRequest, TResponse) or Result<TSuccess, TError>).",
                            diagnosticLocation);
                    }
                }
            }
            else if ((definition.Name == "IPipelineBehavior" || definition.Name == "IStreamPipelineBehavior")
                && definition.Arity == 2 && !symbol.IsAbstract && !symbol.IsStatic && iface.TypeArguments.Length == 2)
            {
                var isStream = definition.Name == "IStreamPipelineBehavior";
                if (isStream && symbol.TypeKind != TypeKind.Class)
                {
                    unsupported ??= new UnsupportedModel(
                        $"The stream pipeline behavior '{symbol.ToDisplayString()}' must be a class so it can be registered with dependency injection.",
                        diagnosticLocation);
                }
                else if (isStream)
                {
                    ReadBehavior(symbol, iface, diagnosticLocation, true, ref sawStreamBehavior,
                        ref streamBehavior, ref unsupported);
                }
                else
                {
                    ReadBehavior(symbol, iface, diagnosticLocation, includeUnsupported, ref sawBehavior,
                        ref behavior, ref unsupported);
                }
            }
        }

        var (eligibility, filterError) = PipelineFilters.Read(symbol);
        if (eligibility is not null)
        {
            if (behavior is null && decorator is null && streamBehavior is null)
            {
                filterError = $"Pipeline filter on '{symbol.ToDisplayString()}' requires a supported pipeline behavior or opted-in handler decorator.";
            }

            if (behavior is not null)
            {
                behavior = behavior with { Eligibility = eligibility };
            }

            if (decorator is not null)
            {
                decorator = decorator with { Eligibility = eligibility };
            }

            if (streamBehavior is not null)
            {
                streamBehavior = streamBehavior with { Eligibility = eligibility };
            }
        }

        // Do not register an invalidly filtered component as an unrestricted one.
        if (filterError is not null)
        {
            behavior = null;
            decorator = null;
            streamBehavior = null;
        }

        if (request is null && handler is null && behavior is null && decorator is null && notification is null
            && notificationHandler is null && streamRequest is null && streamHandler is null && streamBehavior is null && unsupported is null
            && filterError is null)
        {
            return null;
        }

        var (moduleKey, moduleError) = MediatorModules.ReadMembership(symbol);
        return new MediatorCandidate(request, handler, behavior, decorator, notification, notificationHandler, streamRequest, streamHandler, unsupported)
        {
            StreamBehavior = streamBehavior,
            ModuleKey = moduleKey,
            ModuleError = moduleError,
            InvalidPipelineFilter = filterError is null ? null : new UnsupportedModel(filterError, diagnosticLocation),
        };
    }

    private static void ReadBehavior(
        INamedTypeSymbol symbol,
        INamedTypeSymbol iface,
        DiagnosticLocation diagnosticLocation,
        bool includeUnsupported,
        ref bool sawBehavior,
        ref BehaviorModel? behavior,
        ref UnsupportedModel? unsupported)
    {
        if (sawBehavior)
        {
            unsupported ??= new UnsupportedModel(
                $"'{symbol.ToDisplayString()}' implements multiple {iface.Name} interfaces. Use a separate behavior class per request/response pair.",
                diagnosticLocation);
            behavior = null;
            return;
        }

        sawBehavior = true;
        if (symbol.Arity > 0)
        {
            if (TryReadOpenPattern(symbol, iface, out var responseTemplate, out var arity, out var constraints))
            {
                behavior = new BehaviorModel(
                    true, symbol.ToDisplayString(), null, null, null, RenderUnbound(symbol),
                    arity, responseTemplate, constraints, ReadOrder(symbol), diagnosticLocation);
                return;
            }
        }
        else if (!ContainsTypeParameter(iface.TypeArguments[0]) && !ContainsTypeParameter(iface.TypeArguments[1]))
        {
            behavior = new BehaviorModel(
                false, RenderType(symbol), RenderType(iface.TypeArguments[0]), RenderType(iface.TypeArguments[1]),
                RenderType(symbol), null, 0, null, BehaviorConstraints.None, ReadOrder(symbol), diagnosticLocation);
            return;
        }

        if (includeUnsupported && unsupported is null)
        {
            var role = iface.Name == "IStreamPipelineBehavior" ? "stream pipeline behavior" : "pipeline behavior";
            unsupported = new UnsupportedModel(
                $"The {role} '{symbol.ToDisplayString()}' is not supported; a behavior must be a closed non-generic type or a top-level generic type whose first type parameter is the request and whose response type is built from the remaining type parameters (for example (TRequest, TResponse) or Result<TSuccess, TError>).",
                diagnosticLocation);
        }
    }

    /// <summary>
    /// Collects public handlers and pipeline behaviors from referenced assemblies that reference
    /// ResulTus.Mediator. Roslyn metadata symbols only; nothing is loaded or invoked at runtime.
    /// </summary>
    internal static ImmutableArray<MediatorCandidate> FromReferences(
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var results = ImmutableArray.CreateBuilder<MediatorCandidate>();
        var seenAssemblies = new HashSet<string>(System.StringComparer.Ordinal);

        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!seenAssemblies.Add(assembly.Name) || !ReferencesMediator(assembly))
            {
                continue;
            }

            CollectNamespace(assembly.GlobalNamespace, results, cancellationToken);
        }

        return results.ToImmutable();
    }

    private static bool ReferencesMediator(IAssemblySymbol assembly)
    {
        if (assembly.Name == MediatorNamespace)
        {
            return false;
        }

        foreach (var module in assembly.Modules)
        {
            foreach (var reference in module.ReferencedAssemblies)
            {
                if (reference.Name == MediatorNamespace)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void CollectNamespace(
        INamespaceSymbol scope,
        ImmutableArray<MediatorCandidate>.Builder results,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var type in scope.GetTypeMembers())
        {
            CollectType(type, results, cancellationToken);
        }

        foreach (var child in scope.GetNamespaceMembers())
        {
            CollectNamespace(child, results, cancellationToken);
        }
    }

    private static void CollectType(
        INamedTypeSymbol type,
        ImmutableArray<MediatorCandidate>.Builder results,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsPubliclyAccessible(type))
        {
            return;
        }

        var candidate = ExtractSymbol(
            type,
            Location.None,
            includeRequest: false,
            includeUnsupported: false,
            requirePublic: true);
        if (candidate is not null)
        {
            results.Add(candidate);
        }

        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, results, cancellationToken);
        }
    }

    private static bool IsPubliclyAccessible(INamedTypeSymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryReadOpenPattern(
        INamedTypeSymbol symbol,
        INamedTypeSymbol iface,
        out TypeShape responseTemplate,
        out int arity,
        out BehaviorConstraints constraints)
    {
        responseTemplate = TypeShape.Parameter(0);
        arity = symbol.Arity;
        constraints = BehaviorConstraints.None;

        if (symbol.Arity < 1 || symbol.ContainingType is not null)
        {
            return false;
        }

        if (iface.TypeArguments[0] is not ITypeParameterSymbol requestParameter
            || !SymbolEqualityComparer.Default.Equals(requestParameter, symbol.TypeParameters[0]))
        {
            return false;
        }

        var parameters = new Dictionary<ITypeParameterSymbol, int>(SymbolEqualityComparer.Default);
        for (var index = 0; index < symbol.TypeParameters.Length; index++)
        {
            parameters[symbol.TypeParameters[index]] = index;
        }

        if (ContainsUnknownTypeParameter(iface.TypeArguments[1], parameters))
        {
            return false;
        }

        var template = TypeShape.FromSymbol(iface.TypeArguments[1], parameters);
        if (template.ContainsParameter(0))
        {
            return false;
        }

        var used = new bool[symbol.Arity];
        template.MarkParameters(used);
        for (var index = 1; index < symbol.Arity; index++)
        {
            if (!used[index])
            {
                return false;
            }
        }

        responseTemplate = template;
        constraints = ConstraintFacts.BuildConstraints(symbol, parameters);
        return true;
    }

    private static bool ContainsUnknownTypeParameter(
        ITypeSymbol type,
        IReadOnlyDictionary<ITypeParameterSymbol, int> parameters)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            return !parameters.ContainsKey(parameter);
        }

        if (type is IArrayTypeSymbol array)
        {
            return ContainsUnknownTypeParameter(array.ElementType, parameters);
        }

        if (type is INamedTypeSymbol named)
        {
            foreach (var argument in named.TypeArguments)
            {
                if (ContainsUnknownTypeParameter(argument, parameters))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int ReadOrder(INamedTypeSymbol symbol) => ReadOrder(symbol, "PipelineBehaviorAttribute");

    private static bool HasAttribute(INamedTypeSymbol symbol, string name)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is not null
                && attributeClass.Name == name
                && attributeClass.Arity == 0
                && attributeClass.ContainingNamespace?.ToDisplayString() == MediatorNamespace)
            {
                return true;
            }
        }

        return false;
    }

    private static int ReadOrder(INamedTypeSymbol symbol, string attributeName)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is null
                || attributeClass.Name != attributeName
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
