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

    private static readonly DiagnosticDescriptor UnhandledStreamRequest = new(
        id: "RESULTMED004",
        title: "Stream request has no handler",
        messageFormat: "The stream request type '{0}' has no IStreamRequestHandler implementation in this compilation",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor ExcludedHandler = new(
        id: "RESULTMED005",
        title: "Request handler excluded by module selection",
        messageFormat: "The handler for request '{0}' was excluded from this composition root by mediator module selection",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidModule = new(
        id: "RESULTMED006",
        title: "Invalid mediator module selection",
        messageFormat: "{0}",
        category: "ResulTus.Mediator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidPipelineFilter = new(
        id: "RESULTMED007",
        title: "Invalid pipeline filter",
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
            static (compilation, cancellationToken) => (
                Candidates: MediatorExtraction.FromReferences(compilation, cancellationToken),
                Selection: MediatorModules.ReadSelection(compilation),
                SupportsCollectingPublisher: compilation.GetTypeByMetadataName("ResulTus.Mediator.ICollectingNotificationPublisher") is not null));

        context.RegisterSourceOutput(
            candidates.Collect().Combine(referenced),
            static (productionContext, input) => Emit(
                productionContext, input.Left, input.Right.Candidates, input.Right.Selection, input.Right.SupportsCollectingPublisher));
    }

    private static void Emit(
        SourceProductionContext context,
        ImmutableArray<MediatorCandidate> collected,
        ImmutableArray<MediatorCandidate> referenced,
        ModuleSelection selection,
        bool supportsCollectingPublisher)
    {
        var excludedRequests = new HashSet<string>(StringComparer.Ordinal);
        var excludedStreams = new HashSet<string>(StringComparer.Ordinal);
        if (selection.Enabled)
        {
            foreach (var error in selection.Errors
                .Concat(collected.Concat(referenced).Select(candidate => candidate.ModuleError).Where(error => error is not null).Select(error => error!))
                .Distinct(StringComparer.Ordinal).OrderBy(error => error, StringComparer.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidModule, Location.None, error));
            }

            collected = FilterCandidates(collected, selection, excludedRequests, excludedStreams);
            referenced = FilterCandidates(referenced, selection, excludedRequests, excludedStreams);
        }

        foreach (var invalid in collected.Concat(referenced)
            .Select(candidate => candidate.InvalidPipelineFilter)
            .OfType<UnsupportedModel>()
            .GroupBy(component => component.Message, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var component = invalid.First();
            context.ReportDiagnostic(Diagnostic.Create(InvalidPipelineFilter, component.Location.ToLocation(), component.Message));
        }

        var requests = new Dictionary<string, RequestModel>(StringComparer.Ordinal);
        var handlers = new Dictionary<string, HandlerModel>(StringComparer.Ordinal);
        var behaviors = new Dictionary<string, BehaviorModel>(StringComparer.Ordinal);
        var decorators = new Dictionary<string, BehaviorModel>(StringComparer.Ordinal);
        var notifications = new Dictionary<string, NotificationModel>(StringComparer.Ordinal);
        var notificationHandlers = new Dictionary<string, NotificationHandlerModel>(StringComparer.Ordinal);
        var streamRequests = new Dictionary<string, StreamRequestModel>(StringComparer.Ordinal);
        var streamHandlers = new Dictionary<string, StreamHandlerModel>(StringComparer.Ordinal);
        var streamBehaviors = new Dictionary<string, BehaviorModel>(StringComparer.Ordinal);
        var unsupportedComponents = new Dictionary<string, UnsupportedModel>(StringComparer.Ordinal);

        AddCandidates(collected, requests, handlers, behaviors, decorators, notifications, notificationHandlers, streamRequests, streamHandlers, streamBehaviors, unsupportedComponents);
        AddCandidates(referenced, requests, handlers, behaviors, decorators, notifications, notificationHandlers, streamRequests, streamHandlers, streamBehaviors, unsupportedComponents);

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
                diagnostics.Add((excludedRequests.Contains(request.Key) ? ExcludedHandler : UnhandledRequest,
                    request.Location, new object[] { request.DisplayName }));
            }
        }

        var validStreams = new List<StreamHandlerModel>();
        foreach (var group in streamHandlers.Values.GroupBy(handler => handler.RequestKey, StringComparer.Ordinal))
        {
            var ordered = group.OrderBy(handler => handler.HandlerTypeName, StringComparer.Ordinal).ToList();
            if (ordered.Count == 1)
            {
                validStreams.Add(ordered[0]);
                continue;
            }

            var location = streamRequests.TryGetValue(group.Key, out var request)
                ? request.Location : ordered[0].Location;
            var names = string.Join(", ", ordered.Select(handler => "'" + handler.HandlerDisplayName + "'"));
            diagnostics.Add((DuplicateHandler, location, new object[] { ordered[0].RequestDisplayName, names }));
        }

        var handledStreamRequests = new HashSet<string>(
            streamHandlers.Values.Select(handler => handler.RequestKey),
            StringComparer.Ordinal);
        foreach (var streamRequest in streamRequests.Values.OrderBy(request => request.Key, StringComparer.Ordinal))
        {
            if (!handledStreamRequests.Contains(streamRequest.Key))
            {
                diagnostics.Add((excludedStreams.Contains(streamRequest.Key) ? ExcludedHandler : UnhandledStreamRequest,
                    streamRequest.Location, new object[] { streamRequest.DisplayName }));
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

        var notificationOrder = notifications.ToDictionary(
            pair => pair.Key, pair => pair.Value.Specificity, StringComparer.Ordinal);
        foreach (var handler in notificationHandlers.Values)
        {
            notificationOrder[handler.NotificationKey] = handler.Specificity;
        }

        var notificationEntries = new List<NotificationEntry>();
        foreach (var notificationKey in notificationOrder.Keys
            .OrderByDescending(key => notificationOrder[key])
            .ThenBy(key => key, StringComparer.Ordinal))
        {
            var handlersForNotification = notificationHandlers.Values
                .Where(handler => handler.NotificationKey == notificationKey)
                .OrderBy(handler => handler.HandlerTypeName, StringComparer.Ordinal)
                .ToList();
            notificationEntries.Add(new NotificationEntry(notificationEntries.Count, notificationKey, handlersForNotification));
        }

        var orderedStreamBehaviors = streamBehaviors.Values
            .OrderBy(behavior => behavior.Order)
            .ThenBy(behavior => behavior.SortName, StringComparer.Ordinal)
            .ToList();

        var streamEntries = validStreams
            .OrderByDescending(handler => handler.Specificity)
            .ThenBy(handler => handler.RequestKey, StringComparer.Ordinal)
            .Select((handler, index) =>
            {
                var applicable = new List<AppliedBehavior>();
                foreach (var behavior in orderedStreamBehaviors)
                {
                    if (TryCloseBehavior(behavior, handler.RequestKey, handler.ResponseKey, handler.ResponseShape,
                        handler.Facts, handler.RequestMarkers, out var closedType))
                    {
                        applicable.Add(new AppliedBehavior(closedType));
                    }
                }

                return new StreamEntry(index, handler, applicable);
            })
            .ToList();

        if (!selection.Enabled && validHandlers.Count == 0 && notificationEntries.Count == 0 && streamEntries.Count == 0)
        {
            return;
        }

        var orderedBehaviors = behaviors.Values
            .OrderBy(behavior => behavior.Order)
            .ThenBy(behavior => behavior.SortName, StringComparer.Ordinal)
            .ToList();
        var orderedDecorators = decorators.Values
            .OrderBy(decorator => decorator.Order)
            .ThenBy(decorator => decorator.SortName, StringComparer.Ordinal)
            .ToList();

        var entries = new List<MediatorEntry>();
        foreach (var handler in validHandlers.OrderByDescending(handler => handler.Specificity)
            .ThenBy(handler => handler.RequestKey, StringComparer.Ordinal))
        {
            var applicable = new List<AppliedBehavior>();
            foreach (var behavior in orderedBehaviors)
            {
                if (TryCloseBehavior(behavior, handler.RequestKey, handler.ResponseKey, handler.ResponseShape,
                    handler.Facts, handler.RequestMarkers, out var closedType))
                {
                    applicable.Add(new AppliedBehavior(closedType));
                }
            }

            foreach (var decorator in orderedDecorators)
            {
                if (TryCloseBehavior(decorator, handler.RequestKey, handler.ResponseKey, handler.ResponseShape,
                    handler.Facts, handler.RequestMarkers, out var closedType))
                {
                    applicable.Add(new AppliedBehavior(closedType));
                }
            }

            entries.Add(new MediatorEntry(entries.Count, handler, applicable));
        }

        context.AddSource(
            "ResulTus.Mediator.Generated.GeneratedMediator.g.cs",
            SourceText.From(MediatorEmitter.Emit(entries, notificationEntries, streamEntries, supportsCollectingPublisher), Encoding.UTF8));
    }

    private static ImmutableArray<MediatorCandidate> FilterCandidates(
        ImmutableArray<MediatorCandidate> candidates,
        ModuleSelection selection,
        HashSet<string> excludedRequests,
        HashSet<string> excludedStreams)
    {
        var active = ImmutableArray.CreateBuilder<MediatorCandidate>();
        foreach (var candidate in candidates)
        {
            // Invalid memberships have already been diagnosed; do not treat them as unmarked.
            if (candidate.ModuleError is not null)
            {
                continue;
            }

            if (selection.IsActive(candidate.ModuleKey))
            {
                active.Add(candidate);
                continue;
            }

            if (candidate.Handler is { } handler)
            {
                excludedRequests.Add(handler.RequestKey);
            }

            if (candidate.StreamHandler is { } stream)
            {
                excludedStreams.Add(stream.RequestKey);
            }
        }

        return active.ToImmutable();
    }

    private static bool TryCloseBehavior(
        BehaviorModel behavior,
        string requestKey,
        string responseKey,
        TypeShape responseShape,
        FactSet facts,
        PipelineMarkers requestMarkers,
        out string closedType)
    {
        if (!behavior.Eligibility.Allows(requestMarkers))
        {
            closedType = string.Empty;
            return false;
        }

        if (!behavior.IsOpenGeneric)
        {
            if (behavior.ClosedRequestKey == requestKey
                && behavior.ClosedResponseKey == responseKey)
            {
                closedType = behavior.ClosedTypeName!;
                return true;
            }

            closedType = string.Empty;
            return false;
        }

        var bindings = new TypeShape?[behavior.OpenArity];
        if (behavior.ResponseTemplate is null
            || !behavior.ResponseTemplate.TryUnify(responseShape, bindings))
        {
            closedType = string.Empty;
            return false;
        }

        var arguments = new string[behavior.OpenArity];
        arguments[0] = requestKey;
        for (var index = 1; index < arguments.Length; index++)
        {
            if (bindings[index] is null)
            {
                closedType = string.Empty;
                return false;
            }

            arguments[index] = bindings[index]!.Rendered;
        }

        if (!behavior.Constraints.IsSatisfiedBy(facts, arguments))
        {
            closedType = string.Empty;
            return false;
        }

        closedType = behavior.OpenDefinitionName + "<" + string.Join(", ", arguments) + ">";
        return true;
    }

    private static void AddCandidates(
        ImmutableArray<MediatorCandidate> candidates,
        Dictionary<string, RequestModel> requests,
        Dictionary<string, HandlerModel> handlers,
        Dictionary<string, BehaviorModel> behaviors,
        Dictionary<string, BehaviorModel> decorators,
        Dictionary<string, NotificationModel> notifications,
        Dictionary<string, NotificationHandlerModel> notificationHandlers,
        Dictionary<string, StreamRequestModel> streamRequests,
        Dictionary<string, StreamHandlerModel> streamHandlers,
        Dictionary<string, BehaviorModel> streamBehaviors,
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

            if (candidate.Decorator is { } decorator)
            {
                var key = decorator.IsOpenGeneric ? decorator.OpenDefinitionName! : decorator.ClosedTypeName!;
                if (!decorators.ContainsKey(key))
                {
                    decorators.Add(key, decorator);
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

            if (candidate.StreamRequest is { } streamRequest && !streamRequests.ContainsKey(streamRequest.Key))
            {
                streamRequests.Add(streamRequest.Key, streamRequest);
            }

            if (candidate.StreamBehavior is { } streamBehavior)
            {
                var key = streamBehavior.IsOpenGeneric ? streamBehavior.OpenDefinitionName! : streamBehavior.ClosedTypeName!;
                if (!streamBehaviors.ContainsKey(key))
                {
                    streamBehaviors.Add(key, streamBehavior);
                }
            }

            if (candidate.StreamHandler is { } streamHandler
                && !streamHandlers.ContainsKey(streamHandler.HandlerTypeName))
            {
                streamHandlers.Add(streamHandler.HandlerTypeName, streamHandler);
            }
        }
    }
}
