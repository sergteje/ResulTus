// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// Generates the closed, reflection-free mediator dispatcher for the handlers and pipeline
/// behaviors declared in the compilation.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MediatorGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor UnhandledRequest = new(
        id: "RESULTMED001",
        title: "Request has no handler",
        messageFormat: "The request type '{0}' has no IRequestHandler implementation in this compilation",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DuplicateHandler = new(
        id: "RESULTMED002",
        title: "Request has more than one handler",
        messageFormat: "The request type '{0}' has more than one handler: {1}",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnsupportedShape = new(
        id: "RESULTMED003",
        title: "Unsupported mediator component shape",
        messageFormat: "{0}",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax,
                static (syntaxContext, cancellationToken) => MediatorExtraction.Extract(syntaxContext, cancellationToken))
            .Where(static candidate => candidate is not null)
            .Select(static (candidate, _) => candidate!);

        var referenced = context.CompilationProvider.Select(
            static (compilation, cancellationToken) => MediatorExtraction.FromReferences(compilation, cancellationToken));

        context.RegisterSourceOutput(
            candidates.Collect().Combine(referenced),
            static (productionContext, input) => Emit(productionContext, input.Left, input.Right));
    }

    private static void Emit(
        SourceProductionContext context,
        ImmutableArray<MediatorCandidate> collected,
        ImmutableArray<MediatorCandidate> referenced)
    {
        var requests = new Dictionary<string, RequestModel>(StringComparer.Ordinal);
        var handlers = new Dictionary<string, HandlerModel>(StringComparer.Ordinal);
        var behaviors = new Dictionary<string, BehaviorModel>(StringComparer.Ordinal);
        var notifications = new Dictionary<string, NotificationModel>(StringComparer.Ordinal);
        var notificationHandlers = new Dictionary<string, NotificationHandlerModel>(StringComparer.Ordinal);
        var unsupportedComponents = new Dictionary<string, UnsupportedModel>(StringComparer.Ordinal);

        AddCandidates(collected, requests, handlers, behaviors, notifications, notificationHandlers, unsupportedComponents);
        AddCandidates(referenced, requests, handlers, behaviors, notifications, notificationHandlers, unsupportedComponents);

        var handlersByRequest = handlers.Values
            .GroupBy(handler => handler.RequestKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(h => h.HandlerTypeName, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);

        var validHandlers = new List<HandlerModel>();
        var diagnostics = new List<(DiagnosticDescriptor Descriptor, DiagnosticLocation Location, object[] Arguments)>();

        foreach (var pair in handlersByRequest.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var requestKey = pair.Key;
            var group = pair.Value;
            if (group.Count > 1)
            {
                var location = requests.TryGetValue(requestKey, out var declaredRequest)
                    ? declaredRequest.Location
                    : group[0].Location;
                var names = string.Join(", ", group.Select(handler => "'" + handler.HandlerDisplayName + "'"));
                diagnostics.Add((DuplicateHandler, location, new object[] { group[0].RequestDisplayName, names }));
                continue;
            }

            validHandlers.Add(group[0]);
        }

        foreach (var request in requests.Values.OrderBy(request => request.Key, StringComparer.Ordinal))
        {
            if (!handlersByRequest.ContainsKey(request.Key))
            {
                diagnostics.Add((UnhandledRequest, request.Location, new object[] { request.DisplayName }));
            }
        }

        foreach (var diagnostic in diagnostics)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                diagnostic.Descriptor,
                diagnostic.Location.ToLocation(),
                diagnostic.Arguments));
        }

        foreach (var unsupported in unsupportedComponents.Values.OrderBy(component => component.Message, StringComparer.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                UnsupportedShape,
                unsupported.Location.ToLocation(),
                unsupported.Message));
        }

        var notificationEntries = new List<NotificationEntry>();
        foreach (var notificationKey in notifications.Keys
            .Concat(notificationHandlers.Values.Select(handler => handler.NotificationKey))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal))
        {
            var handlersForNotification = notificationHandlers.Values
                .Where(handler => handler.NotificationKey == notificationKey)
                .OrderBy(handler => handler.HandlerTypeName, StringComparer.Ordinal)
                .ToList();
            notificationEntries.Add(new NotificationEntry(notificationEntries.Count, notificationKey, handlersForNotification));
        }

        if (validHandlers.Count == 0 && notificationEntries.Count == 0)
        {
            return;
        }

        var orderedBehaviors = behaviors.Values
            .OrderBy(behavior => behavior.Order)
            .ThenBy(behavior => behavior.SortName, StringComparer.Ordinal)
            .ToList();

        var entries = new List<MediatorEntry>();
        foreach (var handler in validHandlers.OrderBy(handler => handler.RequestKey, StringComparer.Ordinal))
        {
            var applicable = orderedBehaviors
                .Where(behavior => behavior.IsOpenGeneric
                    || (behavior.ClosedRequestKey == handler.RequestKey
                        && behavior.ClosedResponseKey == handler.ResponseKey))
                .ToList();
            entries.Add(new MediatorEntry(entries.Count, handler, applicable));
        }

        context.AddSource(
            "ResulTus.Mediator.Generated.GeneratedMediator.g.cs",
            SourceText.From(MediatorEmitter.Emit(entries, notificationEntries), Encoding.UTF8));
    }

    private static void AddCandidates(
        ImmutableArray<MediatorCandidate> candidates,
        Dictionary<string, RequestModel> requests,
        Dictionary<string, HandlerModel> handlers,
        Dictionary<string, BehaviorModel> behaviors,
        Dictionary<string, NotificationModel> notifications,
        Dictionary<string, NotificationHandlerModel> notificationHandlers,
        Dictionary<string, UnsupportedModel> unsupportedComponents)
    {
        foreach (var candidate in candidates)
        {
            if (candidate.Unsupported is { } unsupported
                && !unsupportedComponents.ContainsKey(unsupported.Message))
            {
                unsupportedComponents.Add(unsupported.Message, unsupported);
            }

            if (candidate.Request is { } request && !requests.ContainsKey(request.Key))
            {
                requests.Add(request.Key, request);
            }

            if (candidate.Handler is { } handler && !handlers.ContainsKey(handler.HandlerTypeName))
            {
                handlers.Add(handler.HandlerTypeName, handler);
            }

            if (candidate.Behavior is { } behavior)
            {
                var key = behavior.IsOpenGeneric ? behavior.OpenDefinitionName! : behavior.ClosedTypeName!;
                if (!behaviors.ContainsKey(key))
                {
                    behaviors.Add(key, behavior);
                }
            }

            if (candidate.Notification is { } notification && !notifications.ContainsKey(notification.Key))
            {
                notifications.Add(notification.Key, notification);
            }

            if (candidate.NotificationHandler is { } notificationHandler
                && !notificationHandlers.ContainsKey(notificationHandler.HandlerTypeName))
            {
                notificationHandlers.Add(notificationHandler.HandlerTypeName, notificationHandler);
            }
        }
    }
}
