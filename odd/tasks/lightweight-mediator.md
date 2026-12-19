# Lightweight source-generated mediator

**Objective.** Prototype a reflection-free, AOT-safe, Result-friendly mediator (`ResulTus.Mediator`)
to measure before committing to a shipped package. One request, one handler, one behavior and an
AOT smoke through the existing `AotSmoke` sample. The prototype lives under `samples/MediatorSpike/`
so it does not enter the shipped surface, DocFX metadata, API snapshots or the coverage gate.
**Branch.** `feat/lightweight-mediator`
**Delivery.** Local work-unit commits on the feature branch; push and package decision stay with
the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj -c Release`).
Allocation evidence only holds in Release.

## Specs

**S1 - Runtime surface.** The prototype assembly exposes, with XML documentation on every public
member: `IRequest<TResponse>`, `IRequestHandler<TRequest, TResponse>` (with
`where TRequest : IRequest<TResponse>`), `RequestHandlerDelegate<TRequest, TResponse>`,
`IPipelineBehavior<TRequest, TResponse>`, `PipelineBehaviorAttribute(int order)` and
`IMediator.Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)`.
Handlers and behaviors return `ValueTask<TResponse>`, so a synchronously completing handler costs
no task allocation, and the delegate takes the request and token so it never needs a closure.

**S2 - Compile-time closed pipeline.** An incremental source generator (`netstandard2.0`,
`IIncrementalGenerator`) discovers request handlers and pipeline behaviors from the compilation and
emits `ResulTus.Mediator.Generated.GeneratedMediator : IMediator`. For every handled request it emits
a private closed wrapper and a static cached pipeline; open generic behaviors are closed with the
concrete request/response types at generation time. Dispatch is a runtime type pattern plus a
typed static wrapper cast; the generated source contains no reflection, no assembly scanning, no
`MakeGenericType`, no `Activator` and no `typeof` lookups.

**S3 - Behavior ordering and short-circuit.** A behavior applies to a request when it is closed for
that request's types or open generic over `(TRequest, TResponse)`. Behaviors run in ascending
`PipelineBehaviorAttribute.Order` (lower runs outermost), ties broken by full type name ordinal.
A behavior receives a next delegate and may return without calling it, short-circuiting the rest of
the pipeline. Behaviors take `(TRequest request, RequestHandlerDelegate<TRequest, TResponse> next,
CancellationToken cancellationToken)`.

**S4 - Cancellation and Result values.** The caller's token reaches the handler unchanged; an
`OperationCanceledException` propagates unchanged and is never converted or wrapped. Success and
failure `Result` values flow through behaviors and dispatch untouched.

**S5 - Compile-time diagnostics.** `RESULTMED001` (error) reports a request type that implements
`IRequest<TResponse>` with no matching handler. `RESULTMED002` (error) reports two handlers for the
same request type. Both name the request type; neither produces a dispatcher for the broken pair.

**S6 - Measurable prototype claims.** Tests assert one per rule: handler result flows through a
behavior; behavior short-circuits; ordering follows the attribute; token reaches the handler and
cancellation propagates; generated text has none of the banned reflection tokens; a
synchronously-completing dispatch with one behavior allocates 0 B per call
(`GC.GetAllocatedBytesForCurrentThread`, Release) and records the number in the log.

**S7 - AOT smoke.** `samples/AotSmoke` uses the prototype with one request, one open generic
behavior and one handler; the existing trimmed and Native AOT CI jobs must publish and run it with
0 warnings and 0 errors, and the sample asserts both the success and the failure path.

**S8 - Integration hygiene.** The prototype and its generator live under `samples/MediatorSpike/`;
the test project `tests/ResulTus.Mediator.Tests` is the only addition to `ResulTus.slnx`. No shipped
`src/` project, package version, API snapshot, DocFX scope or coverage-gate entry changes. The full
Release build and test suite stay green and `scripts/SnippetGate` still compiles every block.

**S9 - Package decision deferred.** DI lifetimes, request value types, generic constraints on
handlers/behaviors, streaming and notifications are explicitly out of scope for the prototype and
recorded as open questions for the owner's package decision.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4, S5 | inline | done | 38e412b |
| T2 | S5, S6, S9 | inline | done | 38e412b |
| T3 | S7 | inline | done | this commit |
| T4 | S8, S9 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-19, verbatim).** "Vale que te pareceria meter un nuevo paquete aqui
para crear un mediatr ligero? pregunto eh" — followed by "Mediatr me molesta mucho por su uso de
Reflexion" and "adelante" in reply to the proposal to build the feature as ODD with a spec and a
minimal prototype (one request, one handler, one behavior, AOT smoke) to measure before committing
to a package.

**L2 - Scope decision (2026-12-19).** The prototype is placed under `samples/MediatorSpike/`
instead of `src/`: adding a shipped project to `src/` would immediately pull DocFX metadata,
API-compat snapshots, the coverage gate and package validation into a decision that the owner
has not made yet. The generator follows the existing `ResulTus.SourceGenerators` conventions:
incremental pipeline, value-equality models, stable hint names, no runtime references.

**L3 - Red to green evidence (2026-12-19).** The first build of the prototype failed the
generator's extended analyzer rules with `RS1032` on both diagnostic message formats (trailing
period); both formats were rewritten as single sentences. The first test run failed `Emit` with
`CS0102` on every pipeline test because the nested wrapper class and its static field shared the
`Wrapper0` name; the nested class is now `RequestWrapper0`. `xUnit1051` required the xUnit token
on every `Send` call in tests, and one dynamic source was missing `using System;` for
`OperationCanceledException`. After those fixes:
`dotnet test tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj -c Release` reports
10/10 passing on `net8.0`, `net9.0`, `net10.0` and `net11.0`.

**L4 - Measurement evidence (2026-12-19).** The allocation probe compiles the request, handler,
open generic behavior and a `Runner.Run` delegate through the generator, warms up 100 dispatches
and measures 10,000 synchronously-completing dispatches with
`GC.GetAllocatedBytesForCurrentThread` in Release: **0 B allocated** (the probe asserts `Be(0)`).
The no-reflection test asserts the generated source contains none of `System.Reflection`,
`MakeGenericType`, `Activator`, `GetType(`, `typeof(`, `Assembly.Load`, `Assembly.Get`,
`GetTypes(`, `GetMethods`, `GetConstructors`, `InvokeMember` or `DynamicInvoke`. Open questions
left for the package decision (S9): handler/behavior DI lifetimes (the prototype caches
parameterless instances and therefore assumes stateless components), value-type requests
(boxing through `IRequest<TResponse>`), generic constraints on behaviors, notifications and
streaming.

**L5 - AOT and integration evidence (2026-12-19).** `samples/AotSmoke` references the prototype
runtime plus the generator as `OutputItemType="Analyzer"` and sends one `Greet` request through an
open generic behavior and handler on both the success and the failure path, asserting the behavior
ran twice. The generator project ignores the global `PublishTrimmed`/`PublishAot` properties
(`TreatAsLocalProperty`), because propagating them into a `netstandard2.0` compiler-host assembly
fails `NETSDK1124`, and generated public members carry XML docs so the sample's
`GenerateDocumentationFile` plus warnings-as-errors build stays clean. Evidence:
`dotnet publish samples/AotSmoke/ResulTus.AotSmoke.csproj -c Release /p:PublishTrimmed=true`
succeeded with 0 warnings and the bundled exe printed `aot-smoke: all assertions passed`.
Local Native AOT publish reached the link stage with no IL warnings or errors and failed there
with `LNK1181: cannot open input file 'advapi32.lib'` — this host lacks the Windows SDK libraries
(the same reason the repository runs Native AOT on CI runners). The CI `aot-smoke` and
`aot-smoke-linux` jobs exercise the Native AOT half once the branch is pushed. Full gate:
`dotnet build ResulTus.slnx -c Release` 0 warnings/0 errors; `dotnet test ResulTus.slnx -c Release
--no-build` green in 56 project×framework runs (Mediator 10/10 per framework);
`dotnet run --project scripts/SnippetGate -c Release` compiled 24 documents / 140 blocks. No
shipped `src/` project, package version, API snapshot, DocFX scope or coverage-gate entry changed.

**L6 - Next step (2026-12-19).** Owner decision: promote the prototype into a shipped
`ResulTus.Mediator` package (which reopens DI lifetimes, value-type requests, generic constraints
and the docs/API-snapshot/packaging surface listed in S9), or keep it as a spike; push and PR of
`feat/lightweight-mediator` remain the owner's call.
