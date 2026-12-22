# Mediator behaviors over wrapped result responses

**Objective.** Let `ResulTus.Mediator` close open generic pipeline behaviors and handler decorators
whose response is a type expression over the behavior's remaining type parameters, such as
`IPipelineBehavior<TRequest, Result<TSuccess, TError>>` or
`IPipelineBehavior<TRequest, Result<TSuccess>>`, so a typed `Result<TSuccess, TError>` pipeline can
validate, retry, log and diagnose without reflection and without giving up the typed error. The
generated dispatcher stays reflection-free and AOT-safe.
**Branch.** `feat/mediator-typed-behaviors`
**Delivery.** One work-unit commit on the feature branch; push, version bump/release and PR stay
with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj -c Release`).

## Specs

**S1 - Wrapped response behavior patterns.** A top-level, non-abstract, non-static generic pipeline
behavior whose first type parameter is the request and whose `IPipelineBehavior<TRequest, TResponse>`
response argument is built from the remaining type parameters is supported. The generator unifies
that response template against each handler's closed response type and closes the behavior with the
request type followed by the matched type arguments. Examples supported: identity
`Behavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>`; typed result
`Behavior<TRequest, TSuccess, TError> : IPipelineBehavior<TRequest, Result<TSuccess, TError>>`;
concrete-error result
`Behavior<TRequest, TSuccess> : IPipelineBehavior<TRequest, Result<TSuccess, MyError>>`; single-error
result `Behavior<TRequest, TSuccess> : IPipelineBehavior<TRequest, Result<TSuccess>>`. A behavior whose
template does not match a handler's response is skipped for that handler; matching behaviors run in
the existing order rules and short-circuit/cancellation/Result flow semantics.

**S2 - Wrapped response decorator patterns.** `IHandlerDecorator<TRequest, TResponse>` supports the
same response templates and matching, with the existing `[HandlerDecorator(order)]` ordering and
innermost placement after pipeline behaviors.

**S3 - Diagnostics and compatibility.** `RESULTMED003` continues to reject unsupported component
shapes: a generic handler, a nested generic behavior/decorator, a behavior/decorator whose first
interface argument is not its first type parameter, a template that references the request type
parameter, a response template that contains a type parameter of the component out of scope, or a
type parameter that never appears in the template unless it is the request parameter. Existing closed
behaviors and existing `(TRequest, TResponse)` identity behaviors keep their emitted closures and
allocation behavior. Constraints on behavior/decorator type parameters stay compiler-checked when
the closed type is emitted.

**S4 - Verification.** Dynamic-compilation tests cover typed result behavior short-circuiting with
the typed error, generic error parameters closed across request types, `Result<TSuccess>` wrapper
matching, non-matching templates skipped, decorator wrapper matching, constraints honored and
diagnostics for unsupported shapes; generated source keeps the no-reflection token guard; focused
mediator tests, Release build, full test suite, SnippetGate and API compatibility stay green. The
mediator guide, package READMEs and changelogs describe the supported behavior shapes.

## Tasks

| ID | Specs | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1, S2, S3 | inline | done | `TypeShape`, `HandlerModel.ResponseShape`, `BehaviorModel.ResponseTemplate/OpenArity`, pattern extraction in `MediatorExtraction`, per-handler closure in `MediatorGenerator`, `AppliedBehavior` in the emitter |
| T2 | S1, S2, S3 | inline | done | `MediatorResultBehaviorTests` (typed error short-circuit, generic `(TRequest,TSuccess,TError)` closure across two error types, single-error `Result<TSuccess>` matching vs typed non-match, wrapped decorator, wrapped constraint), multi-assembly wrapped behavior test, typed-result 0 B allocation probe; diagnostics updated for unbound/nested shapes |
| T3 | S4 | inline | done | docs/mediator.md, both package READMEs and changelogs updated; Release build 0 warnings/0 errors; focused mediator tests 31/31; full solution test suite green; SnippetGate 42 documents / 211 blocks |

## Log

**L1 - Owner request (2026-12-22, verbatim).** "Por que no nos vale el Resultus.Mediator? Que
necesitaria Resultus.Mediator para poder usarlo??" followed by "Pues mira lo puedes hacer en el
proyecto de ResulTus que soy yo el propietario".

**L2 - Design decision (2026-12-22).** The runtime package keeps no dependency on `ResulTus`
core: the generator matches open generic components structurally. A top-level generic behavior or
decorator has its first type parameter as the request and its interface response as a pattern over
the remaining type parameters; `TypeShape` unifies that pattern with each handler's closed response
type and binds concrete type arguments. Identity `(TRequest, TResponse)` is the degenerate pattern
`ResponseTemplate = TResponse`; `Result<TSuccess, TError>`, `Result<TSuccess>` and concrete-error
wrappers work through the same path. Non-matching handlers skip the component, so a behavior
targeting one response shape never fails compilation for another shape.

**L3 - Decision (2026-12-22).** A typed-result common interface is not required for the mediator
path once behaviors receive `TSuccess` and `TError`; `ResulTus.Logging`/`Diagnostics` remain
unmodified because their typed-tier structured-field design is a separate API decision. The
blocker for adopting the mediator in a typed `Result<T, RequestError>` pipeline (validation
short-circuit, logging/diagnostics inspection, resilience retry and cache invalidation across
open generic behaviors) is resolved by S1-S2.

**L4 - Evidence (2026-12-22).** `dotnet build ResulTus.slnx -c Release`: 0 warnings / 0 errors.
`dotnet test tests/ResulTus.Mediator.Tests -c Release -f net10.0`: 31/31. Full
`dotnet test ResulTus.slnx -c Release --no-build`: every project/framework run green (including
allocation probes in Release). `dotnet run --project scripts/SnippetGate -c Release`: 42 documents,
211 blocks compiled, none excluded. No public runtime surface changed, so the API-compat snapshots
stay valid; source generator package behavior is documented in both package changelogs. Push,
version bump/release and PR stayed with the owner.

**L5 - Release preparation (2026-12-22).** Owner authorized version bumps for the release
("Si hay que subir versión se sube"). Both mediator packages move to `1.8.0` with the `[1.8.0]`
changelog section; `PackageValidationBaselineVersion` stays at the released `1.7.0` baseline until
the next change after release. Release tags: `ResulTus.Mediator-v1.8.0` and
`ResulTus.Mediator.SourceGenerators-v1.8.0`.

**L6 - Cleanup (2026-12-22).** Moved the root `CHANGELOG.md` entry from `[Unreleased]` to
`[1.8.0] - 2026-12-22`, normalized this task log order and wording, and added `RESULTMED003`
coverage for a response template referencing the request type parameter and for a behavior whose
first interface argument is not its first type parameter. `dotnet test
tests/ResulTus.Mediator.Tests -c Release` green 31/31 on net8/9/10/11.
