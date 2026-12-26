# ResulTus.Mediator — a reflection-free mediator for ResulTus

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Mediator?label=nuget)](https://www.nuget.org/packages/ResulTus.Mediator)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Mediator?label=downloads)](https://www.nuget.org/packages/ResulTus.Mediator)

`ResulTus.Mediator` dispatches requests to handlers through a source-generated pipeline. The
dispatcher is closed at compile time by
[`ResulTus.Mediator.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator.SourceGenerators/README.md):
no reflection, no `MakeGenericType`, no `Activator` and no assembly scanning run at dispatch time.
Handlers return `ValueTask<TResponse>`, so they compose naturally with `Result`/`Result<T>`.

## Install

```bash
dotnet add package ResulTus.Mediator
dotnet add package ResulTus.Mediator.SourceGenerators
```

## Dependencies

The runtime package references `Microsoft.Extensions.DependencyInjection.Abstractions` (10.0.16)
for the generated `AddResulTusMediator` extension and the generated mediator's constructor. It
does not reference `ResulTus` core; a request's response type is generic, with
`Result`/`Result<T>` as the expected convention.

## Usage

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Mediator;

public sealed record MediatorGetUser(string Id) : IRequest<Result<string>>;

public sealed class MediatorGetUserHandler : IRequestHandler<MediatorGetUser, Result<string>>
{
    public ValueTask<Result<string>> Handle(MediatorGetUser request, CancellationToken cancellationToken)
        => new(Result<string>.Success("user:" + request.Id));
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
    public static IServiceCollection AddSampleMediator(this IServiceCollection services)
        => services.AddResulTusMediator();
}
```

## Lifetimes

`AddResulTusMediator(services, lifetime = ServiceLifetime.Scoped)` registers `IMediator` mapped to
`GeneratedMediator`, every handler and every closed behavior with `TryAdd` using the given
lifetime. `GeneratedMediator` resolves its handlers and behaviors once in its constructor and
builds the pipeline delegates there, so:

- the `IMediator` registration lifetime governs the whole pipeline (scoped by default; pass
  `ServiceLifetime.Singleton` or `ServiceLifetime.Transient` for a different shared lifetime);
- dispatching a synchronously-completing request through the same mediator instance allocates
  nothing.

Handlers and behaviors are constructed through the container, so constructor dependencies flow
from it. Register any dependency those constructors need before resolving `IMediator`.

## Behaviors

A behavior is a closed `IPipelineBehavior<TRequest, TResponse>` for one request or a top-level
open generic type whose first type parameter is the request and whose response type is built from
the remaining type parameters: identity `(TRequest, TResponse)`, wrapped typed results such as
`IPipelineBehavior<TRequest, Result<TSuccess, TError>>` or
`IPipelineBehavior<TRequest, Result<TSuccess>>`, or a concrete response wrapper. The generator
matches the template against each handler's response and skips handlers that do not match.
`[PipelineBehavior(order)]` sets its position: lower orders run outermost, ties break by full type
name ordinal. A behavior may return without calling `next`, short-circuiting the pipeline; an
`OperationCanceledException` propagates unchanged and `Result` values flow through untouched.

## Value-type requests

A `struct`/`record struct` request dispatches without boxing through the two-type-parameter
overload, passing both type arguments explicitly:

```csharp
using ResulTus;
using ResulTus.Mediator;

public readonly record struct MediatorCount(int Value) : IRequest<Result<int>>;

public sealed class MediatorCountHandler : IRequestHandler<MediatorCount, Result<int>>
{
    public ValueTask<Result<int>> Handle(MediatorCount request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value));
}

public static class MediatorCountDispatch
{
    public static ValueTask<Result<int>> SendAsync(IMediator mediator)
        => mediator.Send<MediatorCount, Result<int>>(new MediatorCount(1));
}
```

Reference requests keep the ergonomic form `await mediator.Send(new MediatorGetUser("42"))`.

## Streaming behaviors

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

The generated mediator and `AddResulTusMediator` are internal to each assembly; a composition root
by default automatically includes public handlers, decorated handlers, streaming handlers and behaviors from
referenced libraries that reference `ResulTus.Mediator`. Notifications fan out to every
`INotificationHandler<T>` in deterministic order; a notification without handlers is a no-op.
Resolve `ICollectingNotificationPublisher` and call `PublishCollecting` for opt-in sequential
collection of ordinary exceptions in deterministic order as `AggregateException`; cancellation
propagates instead. The usual `INotificationPublisher.Publish` remains stop-first. The same
generated registrations and module selection apply to both strategies;
streaming requests use `IStreamRequest<T>`/`CreateStream`, and `[HandlerDecorator]` wraps handler
calls innermost. Assembly scanning is out of scope.

## Related packages

- [`ResulTus.Mediator.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator.SourceGenerators/README.md)
  — the generator that closes the dispatcher and emits the registration extension.
- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types a handler returns.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Full documentation on GitHub](https://github.com/sergteje/ResulTus#readme) — contract, guides,
  benchmarks.
- [Mediator guide](https://github.com/sergteje/ResulTus/blob/main/docs/mediator.md) — requests,
  handlers, behaviors, DI lifetimes and diagnostics.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
