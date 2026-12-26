# ResulTus.Mediator.SourceGenerators — compile-time mediator dispatch

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Mediator.SourceGenerators?label=nuget)](https://www.nuget.org/packages/ResulTus.Mediator.SourceGenerators)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Mediator.SourceGenerators?label=downloads)](https://www.nuget.org/packages/ResulTus.Mediator.SourceGenerators)

This package is the incremental source generator behind
[`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md).
It reads the request handlers and pipeline behaviors declared in the consuming compilation and
emits `ResulTus.Mediator.Generated.GeneratedMediator` plus the
`AddResulTusMediator(this IServiceCollection, ServiceLifetime)` registration extension. The
generated dispatcher contains no reflection, no `MakeGenericType`, no `Activator`, no `typeof`
lookups and no assembly scanning.

## Install

```bash
dotnet add package ResulTus.Mediator
dotnet add package ResulTus.Mediator.SourceGenerators
```

## Dependencies

- [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md)
  — required in your project: it carries the request/handler/behavior interfaces and brings
  `Microsoft.Extensions.DependencyInjection.Abstractions` transitively for the generated code.

This package declares no package dependency of its own. Its reference to the Roslyn API
(`Microsoft.CodeAnalysis.CSharp`) is private and never enters your package graph.

Compiler compatibility is separate from application runtime compatibility. This package is built
against Roslyn 5.12.0 and ships `analyzers/dotnet/roslyn5.12/cs/` assets. Use the .NET 11 SDK
(`11.0.x`, Roslyn 5.12 or later) for a supported build, even if your project targets .NET 8–10.
Stock .NET 8, 9 and 10 SDK compilers are not supported for these assets: the compiler may skip
them, resulting in missing source or diagnostics. A custom compiler or Visual Studio configuration
is outside the verified SDK matrix. See the [compiler compatibility guide](https://github.com/sergteje/ResulTus/blob/main/docs/compiler-compatibility.md).

## What you get

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Mediator;

public sealed record MediatorCount : IRequest<Result<int>>;

public sealed class MediatorCountHandler : IRequestHandler<MediatorCount, Result<int>>
{
    public ValueTask<Result<int>> Handle(MediatorCount request, CancellationToken cancellationToken)
        => new(Result<int>.Success(41));
}

public static class MediatorCountComposition
{
    public static IServiceCollection RegisterMediatorCount(this IServiceCollection services)
        => services.AddResulTusMediator();
}
```

The generator closes every handler pipeline and every open generic behavior or decorator at compile
time. A top-level generic component's first type parameter is the request and its response is a
template built from the remaining type parameters, so identity `(TRequest, TResponse)` and wrapped
typed results such as `Result<TSuccess, TError>` both close with the handler's concrete types.
Generic constraints are evaluated against the closed handler (`class`, `struct`, `unmanaged`,
`notnull`, `new()` and base/interface constraints); a behavior or decorator whose constraints the
handler does not satisfy is skipped. Closed and open behaviors run in ascending
`[PipelineBehavior(order)]` (lower outermost), ties break by full type name ordinal, and a behavior
may short-circuit by returning without calling `next`.

In a composition root the generator also reads **public** handlers and behaviors from referenced
assemblies that reference `ResulTus.Mediator` through Roslyn metadata symbols, so each application
assembly gets one dispatcher for its own and its referenced libraries' handlers. The generated
types are `internal` to the emitting assembly, so a handler library and the application can coexist
without generated type-name collisions.

Notifications (`INotificationHandler<T>` with `Publish` on `INotificationPublisher`), streaming
(`IStreamRequestHandler<TRequest, TResponse>` with `CreateStream` on `IStreamMediator`, plus
`RESULTMED004` for an unhandled stream request) and decorated handlers
(`IHandlerDecorator<TRequest, TResponse>` marked with `[HandlerDecorator(order)]`) are also closed
at compile time and registered by `AddResulTusMediator`.

The generated `ICollectingNotificationPublisher.PublishCollecting` is a separate opt-in typed
notification chain, using the existing selected handler fields and order. It awaits subscribers
sequentially and aggregates ordinary exceptions in order after the final handler completes.
Cancellation propagates instead of being collected. The default `Publish` chain still stops on
the first exception. No additional handler registration or parallel scoped dispatch is required.
The new interface and its registration are emitted only when the runtime contract exposes the
interface; upgrade both packages to opt in.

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

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `RESULTMED001` | Error | A request type implements `IRequest<TResponse>` with no matching `IRequestHandler<TRequest, TResponse>` in the compilation. |
| `RESULTMED002` | Error | More than one handler handles the same request type; the message names the request and every duplicate handler. |
| `RESULTMED003` | Error | Unsupported component shape: a generic handler, a nested generic behavior or decorator, or a generic behavior/decorator whose first type parameter is not the request or whose response template does not bind its remaining type parameters, or a component implementing multiple handler, behavior or opted-in decorator interfaces of the same kind. |
| `RESULTMED004` | Error | A streaming request has no matching handler. |
| `RESULTMED005` | Info | A locally declared eligible request has only handlers excluded by module selection. |
| `RESULTMED006` | Error | A module marker is invalid or the same module is both included and excluded. |
| `RESULTMED007` | Error | A pipeline filter marker is invalid, contradictory, or applied to an unsupported pipeline component. |

No dispatcher entry is emitted for a broken pair. Valid handlers still emit; unsupported components are
reported rather than silently skipped.

## Related packages

- [`ResulTus.Mediator`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mediator/README.md)
  — the runtime interfaces and generated-code contract.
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
