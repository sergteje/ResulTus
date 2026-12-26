// Copyright (c) ResulTus. All rights reserved.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Mediator.SourceGenerators;

/// <summary>
/// The location of a declaration, decomposed into value-equatable pieces so the incremental
/// pipeline can cache models without holding a <see cref="Location"/> reference.
/// </summary>
/// <param name="Path">The source file path, or <c>null</c> when the declaration has no file.</param>
/// <param name="SourceSpan">The absolute span inside that file.</param>
/// <param name="LineSpan">The same span as line and column positions.</param>
internal sealed record DiagnosticLocation(string? Path, TextSpan SourceSpan, LinePositionSpan LineSpan)
{
    internal static DiagnosticLocation From(Location location)
    {
        return new DiagnosticLocation(
            location.SourceTree?.FilePath,
            location.SourceSpan,
            location.GetLineSpan().Span);
    }

    internal Location ToLocation() =>
        Path is null ? Location.None : Location.Create(Path, SourceSpan, LineSpan);
}

/// <summary>One request type declared in the compilation.</summary>
/// <param name="Key">The fully qualified type name used to match handlers and behaviors.</param>
/// <param name="DisplayName">The type name as a diagnostic shows it.</param>
/// <param name="Location">Where the request is declared.</param>
internal sealed record RequestModel(string Key, string DisplayName, DiagnosticLocation Location);

/// <summary>One request handler declared in the compilation.</summary>
/// <param name="RequestKey">The fully qualified request type it handles.</param>
/// <param name="RequestDisplayName">The request type name as a diagnostic shows it.</param>
/// <param name="ResponseKey">The fully qualified response type it produces.</param>
/// <param name="ResponseShape">The structural response type used to match open behavior templates.</param>
/// <param name="Facts">The request/response type facts used to evaluate generic constraints.</param>
/// <param name="HandlerTypeName">The fully qualified handler type.</param>
/// <param name="HandlerDisplayName">The handler type name as a diagnostic shows it.</param>
/// <param name="Location">Where the handler is declared.</param>
internal sealed record HandlerModel(
    string RequestKey,
    string RequestDisplayName,
    string ResponseKey,
    TypeShape ResponseShape,
    FactSet Facts,
    string HandlerTypeName,
    string HandlerDisplayName,
    DiagnosticLocation Location)
{
    internal int Specificity { get; init; }
    internal PipelineMarkers RequestMarkers { get; init; } = PipelineMarkers.Empty;
}

/// <summary>One pipeline behavior or decorator declared in the compilation.</summary>
/// <param name="IsOpenGeneric">Whether the behavior is generic over request and response.</param>
/// <param name="SortName">The name used to break order ties deterministically.</param>
/// <param name="ClosedRequestKey">The request key when the behavior is closed, else <c>null</c>.</param>
/// <param name="ClosedResponseKey">The response key when the behavior is closed, else <c>null</c>.</param>
/// <param name="ClosedTypeName">The fully qualified type when the behavior is closed, else <c>null</c>.</param>
/// <param name="OpenDefinitionName">The type name without generic arguments when the behavior is open, else <c>null</c>.</param>
/// <param name="OpenArity">The generic arity when the behavior is open, else <c>0</c>.</param>
/// <param name="ResponseTemplate">
/// The response type pattern when the behavior is open, else <c>null</c>. Parameter ordinals index
/// the behavior's type parameters; ordinal 0 is the request and the rest are closed from the
/// handler response.
/// </param>
/// <param name="Constraints">The generic constraints of an open behavior's type parameters.</param>
/// <param name="Order">The value from <c>[PipelineBehavior]</c>, or <c>0</c> without the attribute.</param>
/// <param name="Location">Where the behavior is declared.</param>
internal sealed record BehaviorModel(
    bool IsOpenGeneric,
    string SortName,
    string? ClosedRequestKey,
    string? ClosedResponseKey,
    string? ClosedTypeName,
    string? OpenDefinitionName,
    int OpenArity,
    TypeShape? ResponseTemplate,
    BehaviorConstraints Constraints,
    int Order,
    DiagnosticLocation Location)
{
    internal PipelineEligibility Eligibility { get; init; } = PipelineEligibility.All;
}

/// <summary>One behavior or decorator closed for a specific handler.</summary>
/// <param name="ClosedTypeName">The fully qualified closed behavior or decorator type.</param>
internal sealed record AppliedBehavior(string ClosedTypeName);

/// <summary>One notification type declared in the compilation.</summary>
/// <param name="Key">The fully qualified type name used to match handlers.</param>
/// <param name="DisplayName">The type name as a diagnostic shows it.</param>
/// <param name="Location">Where the notification is declared.</param>
internal sealed record NotificationModel(string Key, string DisplayName, DiagnosticLocation Location)
{
    internal int Specificity { get; init; }
}

/// <summary>One notification handler declared in the compilation or a referenced assembly.</summary>
/// <param name="NotificationKey">The fully qualified notification type it handles.</param>
/// <param name="HandlerTypeName">The fully qualified handler type.</param>
/// <param name="HandlerDisplayName">The handler type name as a diagnostic shows it.</param>
/// <param name="Location">Where the handler is declared.</param>
internal sealed record NotificationHandlerModel(
    string NotificationKey,
    string HandlerTypeName,
    string HandlerDisplayName,
    DiagnosticLocation Location)
{
    internal int Specificity { get; init; }
}

/// <summary>One streaming request type declared in the compilation.</summary>
internal sealed record StreamRequestModel(string Key, string DisplayName, DiagnosticLocation Location);

/// <summary>One streaming handler declared in the compilation or a referenced assembly.</summary>
internal sealed record StreamHandlerModel(
    string RequestKey,
    string RequestDisplayName,
    string ResponseKey,
    TypeShape ResponseShape,
    FactSet Facts,
    string HandlerTypeName,
    string HandlerDisplayName,
    DiagnosticLocation Location)
{
    internal int Specificity { get; init; }
    internal PipelineMarkers RequestMarkers { get; init; } = PipelineMarkers.Empty;
}

/// <summary>A component shape the generator cannot support, with the reason.</summary>
/// <param name="Message">The complete diagnostic message naming the offending type.</param>
/// <param name="Location">Where the component is declared.</param>
internal sealed record UnsupportedModel(string Message, DiagnosticLocation Location);

/// <summary>The roles one declared type plays, each possibly absent.</summary>
/// <param name="Request">The request role, or <c>null</c>.</param>
/// <param name="Handler">The handler role, or <c>null</c>.</param>
/// <param name="Behavior">The behavior role, or <c>null</c>.</param>
/// <param name="Decorator">The decorator role, or <c>null</c>.</param>
/// <param name="Notification">The notification role, or <c>null</c>.</param>
/// <param name="NotificationHandler">The notification handler role, or <c>null</c>.</param>
/// <param name="StreamRequest">The streaming request role, or <c>null</c>.</param>
/// <param name="StreamHandler">The streaming handler role, or <c>null</c>.</param>
/// <param name="Unsupported">The reason the type cannot be used, or <c>null</c>.</param>
internal sealed record MediatorCandidate(
    RequestModel? Request,
    HandlerModel? Handler,
    BehaviorModel? Behavior,
    BehaviorModel? Decorator,
    NotificationModel? Notification,
    NotificationHandlerModel? NotificationHandler,
    StreamRequestModel? StreamRequest,
    StreamHandlerModel? StreamHandler,
    UnsupportedModel? Unsupported)
{
    internal BehaviorModel? StreamBehavior { get; init; }
    internal string? ModuleKey { get; init; }
    internal string? ModuleError { get; init; }
    internal UnsupportedModel? InvalidPipelineFilter { get; init; }
}
