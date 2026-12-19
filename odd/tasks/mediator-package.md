# Mediator packages (promotion from the prototype)

**Objective.** Promote the reflection-free mediator prototype from `samples/MediatorSpike/` to two
shipped packages: `ResulTus.Mediator` (runtime, `net8.0;net9.0;net10.0;net11.0`) and
`ResulTus.Mediator.SourceGenerators` (`netstandard2.0`, packed under
`analyzers/dotnet/roslyn5.12/cs`). Resolve S9 of `odd/tasks/lightweight-mediator.md`: DI lifetimes,
value-type requests and generic constraints.
**Branch.** `feat/mediator-package`
**Delivery.** Work-unit commits on the feature branch; push and PR stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj -c Release`).
Allocation evidence only holds in Release.

## Specs

**S1 - Runtime package.** `src/ResulTus.Mediator` targets `net8.0;net9.0;net10.0;net11.0` and
exposes, XML-documented: `IRequest<TResponse>`, `IRequestHandler<TRequest, TResponse>`,
`RequestHandlerDelegate<TRequest, TResponse>`, `IPipelineBehavior<TRequest, TResponse>`,
`PipelineBehaviorAttribute(int order)` with `Order`, and `IMediator` with
`Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)` and
`Send<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken = default) where
TRequest : IRequest<TResponse>`. It references only
`Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16 (needed by the generated
registration and resolution code); it does not reference `ResulTus` core.

**S2 - DI lifetimes.** `GeneratedMediator` is constructed with an `IServiceProvider`: it resolves
every handler and closed behavior once through `GetRequiredService<T>` and builds the pipeline
delegates once in the constructor. A generated extension
`Microsoft.Extensions.DependencyInjection.ResulTusMediatorServiceCollectionExtensions.AddResulTusMediator(this
IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped)` registers
`IMediator -> GeneratedMediator`, every handler and every closed behavior with `TryAdd` using the
chosen lifetime, so resolver, handlers and behaviors share one lifetime. Dispatch stays
allocation-free because nothing is resolved or built per `Send`.

**S3 - Generator package.** `src/ResulTus.Mediator.SourceGenerators` is an incremental
`IIncrementalGenerator` (`netstandard2.0`, compiled against Roslyn 5.12.0, private assets) that
emits `ResulTus.Mediator.Generated.GeneratedMediator` and the DI extension. Generated source
contains no `System.Reflection`, `MakeGenericType`, `Activator`, `GetType(`, `typeof(`, assembly
scanning or `GetService(Type)` lookups; dispatch is a type pattern plus a typed wrapper cast.

**S4 - Value-type requests.** A `struct`/`record struct` request is handled through
`Send<TRequest, TResponse>` without boxing or heap allocation; class and record requests keep the
ergonomic `Send<TResponse>(IRequest<TResponse>)` overload. Synchronously-completing dispatch with
one open generic behavior allocates 0 B for both a class request and a struct request.

**S5 - Pipeline semantics.** Closed and open generic behaviors apply as in the prototype:
ascending `PipelineBehaviorAttribute.Order` (lower outermost), ties by full type name ordinal;
short-circuit by returning without calling `next`; `OperationCanceledException` propagates
unchanged; `Result` success/failure values flow through untouched.

**S6 - Diagnostics and generic constraints.** `RESULTMED001` (request without handler) and
`RESULTMED002` (duplicate handler) keep their contract and are listed in the analyzer release
tracking files. `RESULTMED003` (error) reports an unsupported component shape instead of silently
skipping it: a generic handler, or a generic behavior that is not a top-level type with exactly
two type parameters used verbatim as `(TRequest, TResponse)`. Open generic behaviors are closed
with the concrete request/response types so that compiler-checked constraints (for example
`where TResponse : struct`) are honored; satisfied constraints compile and run.

**S7 - Packaging and repository integration.** Both projects live in `src/`, are listed in
`ResulTus.slnx`, pack with their own README (install, dependencies, Roslyn minimum 5.12.0,
diagnostics, examples), and pass `dotnet pack` with the expected layout and a README inside.
`Directory.Build.props` version moves to 1.6.0 with a `[1.6.0]` CHANGELOG section. The root
`README.md`/`README.es.md` package tables gain both packages at parity. DocFX metadata covers
`ResulTus.Mediator` and excludes `ResulTus.Mediator.SourceGenerators`. The API-compat snapshot
`ResulTus.Mediator.txt` is regenerated and shipped with the change; the coverage gate includes
`ResulTus.Mediator` (the generator is excluded like the existing Roslyn packages); `SnippetGate`
runs the mediator generator so new README fences compile. `samples/MediatorSpike` is removed;
`samples/AotSmoke` references the shipped projects and resolves the mediator from a real
`ServiceCollection` container.

**S8 - Verification.** Mediator tests cover runtime attribute surface, DI registration/resolution
with a constructor-injected dependency and lifetime sharing, struct dispatch, zero allocation on
class and struct sync dispatch, behavior execution/order/short-circuit/cancellation/failure flow,
diagnostics and the no-reflection generated-text assertion. Full Release build and test suite,
`SnippetGate`, DocFX build, coverage gate, `ApiSnapshot`, `dotnet pack` of the new packages and
the trimmed AotSmoke publish are green; Native AOT proof runs in CI once the branch is pushed.

**S9 - Out of scope.** Notifications, streaming, decorators, assembly scanning and multi-assembly
aggregation (one generated mediator and one `AddResulTusMediator` per consuming assembly) are out
of scope for 1.6.0 and documented as limitations.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S4, S5, S6 | inline | done | d6cf963 |
| T2 | S3, S6, S8 | inline | done | d6cf963 |
| T3 | S7, S8 | inline | done | this commit |
| T4 | S7, S9 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-19, verbatim).** "Promovemos" in reply to the promotion plan:
merge PR #37, open a new feature for the packages, resolving S9 (DI, structs, constraints). PR #37
was merged as `9551b92`; release authentication moved to NuGet Trusted Publishing in `92b4ed3`.

**L2 - Scope decision (2026-12-19).** The runtime package stays free of a `ResulTus` core reference
(the interfaces are generic over the response, so `Result`/`Result<T>` is the expected response but
not a compile-time dependency); the one new dependency is
`Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16, needed by generated registration
and resolution. Handlers and behaviors are resolved once per mediator instance so the scoped or
singleton lifetime of `IMediator` governs the whole pipeline and dispatch stays allocation-free.

**L3 - Red to green evidence (2026-12-19).** Moving the prototype into `src/` and switching the
generated mediator to DI produced these red states before green: the generated `AddResulTusMediator`
extension compiled once the `TryAdd{Singleton,Scoped,Transient}<T>()` registrations were emitted;
the first DI test failed resolving `GreetingFormatter` because the lifetime tests did not register
the handler's constructor dependency (fixed with a shared `CreateServices` helper); the allocation
probe still constructed `GeneratedMediator` through its removed parameterless constructor (fixed to
use the test provider); `samples/AotSmoke` needed XML docs on its now-public handler/behavior `Handle`
members under `GenerateDocumentationFile` + warnings-as-errors. After those fixes:
`dotnet test tests/ResulTus.Mediator.Tests -c Release` reports 18/18 passing on `net8.0`, `net9.0`,
`net10.0` and `net11.0`, including DI injection/lifetime sharing, struct dispatch, both 0 B
allocation probes, constrained open generic behavior, `RESULTMED003`, diagnostics and no-reflection.

**L4 - Packaging and integration evidence (2026-12-19).** `dotnet build ResulTus.slnx -c Release`
0 warnings / 0 errors; `dotnet test ResulTus.slnx -c Release --no-build` 56 project×framework runs
green (ApiCompat 12/12 per framework including the new `ResulTus.Mediator.txt` snapshot);
`scripts/SnippetGate` 26 documents / 143 blocks compiled; `dotnet tool run docfx -- docs/docfx.json`
0 warnings / 0 errors (72 HTML files, metadata covers the twelve shipped libraries);
`scripts/coverage-gate.ps1 -Threshold 0.90` passes 12/12 packages with `ResulTus.Mediator` at
100.00%; `dotnet pack` produced `ResulTus.Mediator.1.6.0.nupkg` (lib net8.0-net11.0, README,
DependencyInjection.Abstractions 10.0.16 dependency) and
`ResulTus.Mediator.SourceGenerators.1.6.0.nupkg` (README,
`analyzers/dotnet/roslyn5.12/cs/ResulTus.Mediator.SourceGenerators.dll`, no lib); both new projects
clear the inherited baseline so a first release has no baseline package to download.
`dotnet publish samples/AotSmoke/ResulTus.AotSmoke.csproj -c Release /p:PublishTrimmed=true`
succeeded with 0 warnings and printed `aot-smoke: all assertions passed` using a real
`ServiceCollection` container. Native AOT stays with the CI `aot-smoke` / `aot-smoke-linux` jobs
once the branch is pushed.

**L5 - Next step (2026-12-19).** Push `feat/mediator-package` and open the PR (owner decision);
with NuGet Trusted Publishing active (`92b4ed3`, policy active on nuget.org) a `v1.6.0` tag publishes
the two new packages and the tested 1.6.0 set. Out of scope for 1.6.0: notifications, streaming,
decorators, assembly scanning and multi-assembly aggregation.
