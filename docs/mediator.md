# Mediator

`ResulTus.Mediator` is a small mediator for request/response use cases whose dispatcher is built at
compile time by `ResulTus.Mediator.SourceGenerators`. There is no reflection at dispatch time: no
`MakeGenericType`, no `Activator`, no `typeof` lookups and no assembly scanning. Handlers return
`ValueTask<TResponse>`, so they compose naturally with `Result` and `Result<T>`.

## Install

```bash
dotnet add package ResulTus
dotnet add package ResulTus.Mediator
dotnet add package ResulTus.Mediator.SourceGenerators
```

`ResulTus.Mediator` carries the request, handler and behavior interfaces and depends on
`Microsoft.Extensions.DependencyInjection.Abstractions` for the generated registration extension.
`ResulTus.Mediator.SourceGenerators` emits the closed dispatcher (`GeneratedMediator`) and the DI
extension (`AddResulTusMediator`).

## Quick start

Declare a request, its handler and a pipeline behavior. The generator sees the handler and closes
a dispatcher for it in the same assembly:

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Mediator;

public sealed record MediatorCreateUser(string Name) : IRequest<Result<Guid>>;

public sealed class MediatorCreateUserHandler : IRequestHandler<MediatorCreateUser, Result<Guid>>
{
    public ValueTask<Result<Guid>> Handle(MediatorCreateUser request, CancellationToken cancellationToken)
        => new(string.IsNullOrWhiteSpace(request.Name)
            ? Result<Guid>.Failure(Error.Validation("NAME_REQUIRED", "A name is required"))
            : Result<Guid>.Success(Guid.NewGuid()));
}

public sealed class MediatorTraceBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
        => next(request, cancellationToken);
}

public static class MediatorComposition
{
    public static IServiceCollection AddUserMediator(this IServiceCollection services)
        => services.AddResulTusMediator();
}
```

Inject `IMediator` where the use case runs; the generated dispatcher matches the concrete request
type and calls the handler through its closed pipeline:

```csharp
public sealed class MediatorUserService
{
    private readonly IMediator _mediator;

    public MediatorUserService(IMediator mediator) => _mediator = mediator;

    public ValueTask<Result<Guid>> CreateAsync(string name, CancellationToken cancellationToken)
        => _mediator.Send(new MediatorCreateUser(name), cancellationToken);
}
```

## Registration and lifetimes

`AddResulTusMediator(services, lifetime = ServiceLifetime.Scoped)` registers `IMediator` mapped to
`GeneratedMediator`, every handler and every closed behavior with `TryAdd` using the given
lifetime. The generated mediator resolves its handlers and behaviors once in its constructor and
builds the pipeline delegates there:

- the `IMediator` registration lifetime governs the whole pipeline (scoped by default; pass
  `ServiceLifetime.Singleton` or `ServiceLifetime.Transient` for a different shared lifetime);
- constructor dependencies of handlers and behaviors come from the container;
- dispatching a synchronously-completing request through the same mediator instance allocates 0 B.

## Behaviors

A behavior is either a closed `IPipelineBehavior<TRequest, TResponse>` for one request or a
top-level open generic type whose first type parameter is the request and whose response type is
built from the remaining type parameters. The identity shape
`Behavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>` and wrapped-result shapes
such as `Behavior<TRequest, TSuccess, TError> : IPipelineBehavior<TRequest, Result<TSuccess, TError>>`
or `Behavior<TRequest, TSuccess> : IPipelineBehavior<TRequest, Result<TSuccess>>` are supported:
the generator matches the response template against each handler's closed response type and closes
the behavior with the matched type arguments. A template that does not match a response is skipped
for that handler, and generic constraints on the behavior (`class`, `struct`, `unmanaged`, `notnull`,
`new()` and base/interface constraints) are evaluated against the closed handler so a non-applicable
behavior or decorator is skipped instead of emitted.

`[PipelineBehavior(order)]` sets the position: lower orders run outermost and ties break by full
type name ordinal. A behavior receives a next delegate and may return without calling it to
short-circuit the pipeline:

```csharp
[PipelineBehavior(0)]
public sealed class MediatorNameGuardBehavior : IPipelineBehavior<MediatorCreateUser, Result<Guid>>
{
    public ValueTask<Result<Guid>> Handle(
        MediatorCreateUser request,
        RequestHandlerDelegate<MediatorCreateUser, Result<Guid>> next,
        CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(request.Name)
            ? new(Result<Guid>.Failure(Error.Validation("NAME_REQUIRED", "A name is required")))
            : next(request, cancellationToken);
}
```

An `OperationCanceledException` propagates unchanged; it is never converted into a failure.
`Result` success and failure values flow through behaviors and dispatch untouched.

A behavior over a wrapped typed result receives the success and error types, so it can validate,
retry or short-circuit with the typed error while staying reflection-free:

```csharp
[PipelineBehavior(0)]
public sealed class MediatorResultGuardBehavior<TRequest, TSuccess>
    : IPipelineBehavior<TRequest, Result<TSuccess, Error>>
    where TRequest : IRequest<Result<TSuccess, Error>>
{
    public ValueTask<Result<TSuccess, Error>> Handle(
        TRequest request,
        RequestHandlerDelegate<TRequest, Result<TSuccess, Error>> next,
        CancellationToken cancellationToken)
        => new(Result<TSuccess, Error>.Failure(Error.Validation("BLOCKED", "blocked")));
}
```

## Value-type requests

A `struct` or `record struct` request dispatches without boxing through the two-type-parameter
`Send` overload, passing both type arguments explicitly:

```csharp
public readonly record struct MediatorCount(int Value) : IRequest<Result<int>>;

public sealed class MediatorCountHandler : IRequestHandler<MediatorCount, Result<int>>
{
    public ValueTask<Result<int>> Handle(MediatorCount request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value + 1));
}

public static class MediatorCountDispatch
{
    public static ValueTask<Result<int>> NextAsync(IMediator mediator)
        => mediator.Send<MediatorCount, Result<int>>(new MediatorCount(41));
}
```

Reference requests keep the shorter form `mediator.Send(new MediatorCreateUser("ada"))`.

## Compile-time diagnostics

The generator reports errors instead of deferring problems to runtime:

| Id | Meaning |
| --- | --- |
| `RESULTMED001` | A request type implements `IRequest<TResponse>` with no matching `IRequestHandler<TRequest, TResponse>`. |
| `RESULTMED002` | More than one handler handles the same request type; the message names the request and every duplicate handler. |
| `RESULTMED003` | Unsupported component shape: a generic handler, a nested generic behavior or decorator, or a generic behavior/decorator whose first type parameter is not the request or whose response template does not bind its remaining type parameters, or a component implementing multiple handler, behavior or opted-in decorator interfaces of the same kind. |

A request with a duplicate handler produces no dispatcher. The generator is built against
Roslyn 5.12.0, which is also the minimum compiler: an older compiler does not load it.

## Notifications

Notifications fan out to every handler: implement `INotification`, add one or more
`INotificationHandler<TNotification>` classes, and call `Publish` on `INotificationPublisher`
(registered by `AddResulTusMediator`). Handlers
run sequentially in deterministic full-type-name order; a notification with no handlers is a
no-op, cancellation propagates, and `AddResulTusMediator` registers every handler with the shared
lifetime. The existing `Publish` stops at the first exception.

For a sequential publication that continues after ordinary failures, resolve
`ICollectingNotificationPublisher` from the generated registrations and await
`PublishCollecting(notification, cancellationToken)`. It invokes the same selected handlers in
the same order and throws an `AggregateException` only after all have completed; inner
exceptions are the original observed exceptions, in handler order (even a single failure is
aggregated). A known notification with no handlers completes normally. Caller cancellation is
checked before dispatch, between handlers and before completing; an observed
`OperationCanceledException` propagates immediately instead of being collected. Cancellation
takes precedence over collected failures. No parallel tasks or changes to the lifetimes,
selection rules or business `Result` types are introduced. A notification type unknown to the
generator remains unsupported. Upgrade both mediator packages to opt into this strategy; a
new generator paired with an older runtime does not emit the new interface or its registration.

```csharp
public sealed record MediatorUserCreated(string Name) : INotification;

public sealed class MediatorAuditHandler : INotificationHandler<MediatorUserCreated>
{
    public ValueTask Handle(MediatorUserCreated notification, CancellationToken cancellationToken)
        => default;
}
```

## Streaming

Streaming requests implement `IStreamRequest<TResponse>` and are handled by
`IStreamRequestHandler<TRequest, TResponse>` returning `IAsyncEnumerable<TResponse>`. Resolve
`IStreamMediator` (registered by `AddResulTusMediator`) and call `CreateStream`; a stream request
without a handler reports `RESULTMED004` at compile time.

```csharp
using System.Runtime.CompilerServices;

public sealed record MediatorNumbers(int Count) : IStreamRequest<int>;

public sealed class MediatorNumbersHandler : IStreamRequestHandler<MediatorNumbers, int>
{
    public async IAsyncEnumerable<int> Handle(
        MediatorNumbers request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var index = 0; index < request.Count; index++)
        {
            await Task.Yield();
            yield return index;
        }
    }
}
```

### Streaming behaviors

Opt in through a class implementing `IStreamPipelineBehavior<TRequest, TResponse>`. The
`StreamHandlerDelegate<TRequest, TResponse>` passed to its `Handle` returns the next asynchronous
sequence, not a task or a wrapped result. Closed classes and supported open generic response
templates follow the same generic constraint, module, `[PipelineBehavior(order)]` and
`[PipelineFilter]` rules as request behaviors. The lowest order is outermost, with ties broken
by the ordinal full type name. Unary behaviors and handler decorators do not wrap streams.

For an opted-in stream, the generated mediator caches delegates for its lifetime, and invokes
the chain on the first `MoveNextAsync`; no elements are buffered. The dispatcher combines the
token passed to `CreateStream` with the consumer enumeration token (e.g. `WithCancellation`).
Forward that effective token to the next step and to its enumeration; use
`[EnumeratorCancellation]` on async iterators. Use `await foreach` or explicitly dispose any
downstream enumerator you acquire, including when you stop early. Disposing the outer enumeration
disposes the active sequence; a behavior that intentionally opens another sequence owns its
disposal. Cancellation and enumeration exceptions propagate normally; a failure-valued
`Result<T>` element is merely an element and is not converted into an exception.

Streams without applicable stream behaviors retain the existing direct handler dispatch and
its cancellation/iteration semantics. There is no automatic buffering, retry, or stream
decorator.

Example transformation:

```csharp
using System.Runtime.CompilerServices;

public sealed class MediatorStreamIncrement<TRequest> : IStreamPipelineBehavior<TRequest, int>
    where TRequest : IStreamRequest<int>
{
    public async IAsyncEnumerable<int> Handle(
        TRequest request,
        StreamHandlerDelegate<TRequest, int> next,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var value in next(request, cancellationToken).WithCancellation(cancellationToken))
        {
            yield return value + 1;
        }
    }
}
```

## Decorators

A decorator implements `IHandlerDecorator<TRequest, TResponse>` and is opted in with
`[HandlerDecorator(order)]`. Decorators are resolved from DI and registered with
`AddResulTusMediator`; they run innermost around the handler, after pipeline behaviors, in ascending
order with ties broken by full type name. Without the attribute the class is not applied. A
top-level generic decorator supports the same response templates as a pipeline behavior, so
`IHandlerDecorator<TRequest, Result<TSuccess, TError>>` closes per matching handler.

```csharp
[HandlerDecorator(0)]
public sealed class MediatorDoublingDecorator : IHandlerDecorator<MediatorCreateUser, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(
        MediatorCreateUser request,
        RequestHandlerDelegate<MediatorCreateUser, Result<Guid>> next,
        CancellationToken cancellationToken)
    {
        var response = await next(request, cancellationToken);
        return response;
    }
}
```

## Multiple assemblies

Handlers and behaviors can live in library projects. A **composition root** (the application
assembly that references those libraries) gets one dispatcher covering its own handlers plus every
**public** handler and behavior found in referenced assemblies that reference
`ResulTus.Mediator`. The scan runs at compile time over Roslyn metadata symbols; nothing is loaded
or inspected at runtime. Handlers in a referenced library must be `public` (and their constructor
dependencies registered in the container). The generated mediator and `AddResulTusMediator`
extension are `internal` to the assembly that emits them, so libraries and the composition root
never collide on generated type names. A library still gets its own internal mediator for its own
handlers.

## Selective pipelines

Add repeatable `[PipelineFilter(typeof(Marker))]` on a behavior or an opted-in handler decorator
to restrict it to matching requests at compile time. The marker may be a non-generic request type,
base type, implemented interface or directly applied attribute type. Attribute matches are exact and
not inherited. Marker identity includes its defining assembly; names alone are not used.

For example, a behavior restricted to commands but not requests directly annotated with
`SkipAuditAttribute` would declare the following attributes (marker types must be defined by the
application or a referenced library):

```text
[PipelineFilter(typeof(ICommand))]
[PipelineFilter(typeof(SkipAuditAttribute), include: false)]
```

With any inclusion, a request must match at least one inclusion marker. Exclusions take precedence;
with exclusions alone, other compatible requests remain eligible. The same marker cannot appear
on both sides. Invalid markers, contradictory rules and filters on unsupported components report
RESULTMED007. Existing components without filters remain unchanged.

Module selection is evaluated first. Filtering is then applied to the concrete request type
before generic closure and pipeline construction; it does not override response templates or
constraints. The generated registration omits unmatched closed components, preserving order and
the inner decorator chain without extra dispatch-time checks or reflection. Use a matching runtime
and generator version for this feature.

## Opt-in module selection

The composition root can include or exclude typed mediator modules at compile time. Annotate a
library assembly with `[assembly: MediatorModule(typeof(SalesMarker))]` to assign a default module
to its components, or annotate individual request, handler, behavior, decorator or notification
classes and structs with `[MediatorModule(typeof(SalesMarker))]`. Type-level assignments override
the assembly default. Markers must be non-generic named types; a marker is identified by its type
and defining assembly, not merely its name.

In the application assembly, use repeatable selection attributes. For example, these directives
select Sales and exclude Legacy from the generated dispatcher (the marker types are defined in
and referenced from their respective projects):

```text
[assembly: MediatorModuleSelection(typeof(SalesMarker))]
[assembly: MediatorModuleSelection(typeof(LegacyMarker), false)]
```

With no selection attributes, existing automatic composition is unchanged. With any inclusion,
only marked components belonging to the included modules are eligible; with exclusions alone,
other marked components remain eligible. Unmarked components always remain eligible. Conflicting
include/exclude declarations for the same marker report RESULTMED006. Referenced assemblies
provide public components as before; selection is determined by the current root, not selection
attributes in referenced assemblies. No runtime scanning or marker instantiation is required.

Filtering happens before handler uniqueness checks and generic pipeline closure, and only eligible
components are registered. Messages and their handlers are independently assigned; mark both when
a declaration and its handler should be excluded together. If a locally declared eligible request
has only deliberately excluded handlers, RESULTMED005 (informational) distinguishes that case from
RESULTMED001/004 (missing handler). Calling an excluded request is not supported by the generated
dispatcher. An explicit selection may produce an empty dispatcher, which can still be registered.

This opt-in feature requires both the runtime package that defines these attributes and the
corresponding generator version; the existing automatic composition continues to work without them.

## Limitations

Assembly scanning is not part of this page's current surface. The generated dispatcher covers
requests, notifications, streaming, handlers, decorators and pipeline behaviors.

## Related

- [`src/ResulTus.Mediator/README.md`](../src/ResulTus.Mediator/README.md) — runtime package.
- [`src/ResulTus.Mediator.SourceGenerators/README.md`](../src/ResulTus.Mediator.SourceGenerators/README.md)
  — generator package.
- [Packages table](../README.md#packages) — the full package list.

### Dispatch precedence and handler shape

Class handlers are tried before interface handlers, with derived types before their ancestors.
Equally specific unrelated types use ordinal type-name order. A stream request has exactly
one handler (RESULTMED002). Use separate classes for different messages within one handler
category (RESULTMED003). Multiple subscribers to the same notification remain supported.
