# Mediator advanced capabilities

**Objective.** Extend the shipped mediator with composition-root multi-assembly aggregation,
notifications, streaming and decorators, keeping the generated dispatcher reflection-free and
AOT-safe. Work is split in four slices on this feature branch; push, version bump/release and PR
stay with the owner.
**Branch.** `feat/mediator-advanced`
**Delivery.** One work-unit commit per capability plus verification/docs integration.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj -c Release`).

## Specs

**S1 - Multi-assembly aggregation (composition root).** The generator in the consuming assembly
also discovers public handlers and pipeline behaviors declared in referenced assemblies that
reference `ResulTus.Mediator`, using Roslyn compilation symbols only (no runtime scanning). The
composition root gets one dispatcher covering its own handlers plus referenced public handlers;
generated types are internal to the assembly so a handler library and the composition root can
coexist without type-name collisions. A request declared in the app whose handler lives in a
referenced assembly produces no `RESULTMED001`; duplicate handlers across assemblies still report
`RESULTMED002`.

**S2 - Notifications.** `INotification`, `INotificationHandler<TNotification>` and
`IMediator.Publish<TNotification>(TNotification, CancellationToken = default)` fan out to every
handler for the notification, sequentially, in deterministic full-type-name order; zero handlers is
a no-op; cancellation propagates; handlers are resolved once per mediator and registered by
`AddResulTusMediator`.

**S3 - Streaming.** `IStreamRequest<TResponse>`, `IStreamRequestHandler<TRequest, TResponse>` and
`IMediator.CreateStream<TResponse>(IStreamRequest<TResponse>, CancellationToken = default)` return
`IAsyncEnumerable<TResponse>`; the generated dispatcher forwards the async enumerable without
reflection; missing handlers report a compile-time diagnostic.

**S4 - Decorators.** A handler decorator wraps the handler call before the handler runs; it is
declared with an attribute and applied in deterministic order; decorators are resolved from DI and
registered with the mediator like handlers. Undecorated handlers keep their existing path.

**S5 - Integration and verification.** Tests cover each rule through public behaviour and dynamic
compilations (including a referenced-library compilation for S1); generated source remains free of
banned reflection tokens; package READMEs and `docs/mediator.md` describe the new capabilities;
API snapshot regenerated if the public runtime surface moves; full Release build/tests,
`SnippetGate`, DocFX, coverage gate and trimmed `AotSmoke` stay green.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S5 | inline | done | this commit |
| T2 | S2, S5 | inline | done | this commit |
| T3 | S3, S5 | inline | done | 32fa002 |
| T4 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-20, verbatim).** "dale y despues agregación multi-ensamblado,
notifications, streaming, decorators" — then "adelante, sin reflexion cierto?" approving
composition-root generation with no runtime reflection.

**L2 - S1 evidence (2026-12-20).** The generator now combines source candidates with candidates
read from referenced assemblies that reference `ResulTus.Mediator`
(`MediatorExtraction.FromReferences`), keeping only publicly accessible types and ignoring requests
from references for diagnostics. Generated `GeneratedMediator` and
`ResulTusMediatorServiceCollectionExtensions` are internal, so libraries and composition roots
coexist. Tests: `MediatorMultiAssemblyTests` compiles a referenced library assembly and dispatches
both app and library requests through one mediator with a real container; total mediator tests
20/20 on net8.0, net9.0, net10.0 and net11.0. Fixed while testing: dynamic compiled assemblies
needed unique assembly names loaded into the default ALC with a resolver for referenced libraries.
