# Arquitectura adoption gaps

**Objective.** Add the additive ResulTus extensions Arquitectura needs before it adopts the
published packages: AspNetCore validation-aware success shapes, a value-driven `Location` factory
and a `ValidationErrors` problem helper; Diagnostics custom activity tags and kind;
Mediator.SourceGenerators constraint-aware closure; SourceGenerators/Analyzers validation of
`[ResultErrors]`, generated error code constants and an inline-`Error` analyzer; Resilience typed
`OnRetry`, options binding, per-`TRequest` policy scoping and a stable 1.0.0; and Contracts async and
DI-aware rules plus a generic typed-result failure bridge.
**Branch.** `feat/arquitectura-adoption-gaps`
**Delivery.** One PR accepted by the owner as a size exception, with one work-unit commit per
package family. Additive public APIs only; FluentValidation parity is deferred; P3 packages
(`Serialization`, `Collections`, `HttpClient`, `Workflow`, `Union`) stay out until real use.
**Test runner.** `dotnet test ResulTus.slnx -c Release`.

## Specs

**S1 - AspNetCore validation-selector overloads on 204/201/202.** Owner requirement:

> Overloads con `validationSelector` en `ToNoContentHttpResult`, `ToCreatedHttpResult` y `ToAcceptedHttpResult` (y sus equivalentes `ActionResult`) para que `RequestError` + `ValidationErrors` siga rindiendo el mapa `errors` en 204/201/202.

Typed `Result<TSuccess, TError>` overloads accept `errorSelector` and `validationSelector` (plus
optional `statusSelector`) for the three named shapes and only on failure; success renders
204/201/202, a non-null validation selection renders 400 with the RFC 9457 `errors` map and never
invokes `errorSelector`, and a null selection falls back to the projected error and status. No
selector runs on success; null arguments throw `ArgumentNullException`; MVC equivalents return
`ActionResult<TSuccess>`.

**S2 - AspNetCore value-driven Location factory.** Owner requirement:

> `ToCreatedHttpResult(Func<TSuccess, string> locationFactory, ...)` y equivalente MVC para `Location` dependiente del valor.

`ToCreatedHttpResult` and `ToCreatedActionResult` gain `Func<TSuccess, string>` overloads for the
generic and typed tiers, with the existing `errorSelector`, `validationSelector` and
`statusSelector` combinations. The factory runs only on success, receives the success value, and a
`null` location it returns throws `InvalidOperationException`; a `null` factory throws
`ArgumentNullException`.

**S3 - AspNetCore ValidationErrors problem helper.** Owner requirement:

> `ToProblemHttpResult(this ValidationErrors validationErrors)` para eliminar el workaround de `Result.Failure(validationErrors).ToHttpResult()`.

Add `ToProblemHttpResult(this ValidationErrors)` and its MVC
`ToProblemActionResult(this ValidationErrors)` counterpart, both rendering the same 400 Bad Request
`errors` map as the validation-result conversions; `null` throws `ArgumentNullException`.

**S4 - Diagnostics custom tags and ActivityKind.** Owner requirement:

> Opción para agregar tags/atributos custom (y opcionalmente `ActivityKind`) en `Measure`/`MeasureValueTaskAsync`, así `DiagnosticsBehavior` conserva el tag `mediator.request` al adoptar el paquete.

Add an immutable options type with `ActivityKind` (default `Internal`) and optional custom tags.
Add overloads for `Measure`, `MeasureAsync` and `MeasureValueTaskAsync` across the unit, generic and
typed tiers. Custom tags apply only to the activity (metrics keep fixed cardinality), reserved
`resul_tus.*` tags written by the library win, no listener means no allocation, and `null` options
throw `ArgumentNullException`.

**S5 - Mediator.SourceGenerators constraint-aware closure.** Owner requirement:

> Constraint-aware closure: evaluar constraints genéricos al cerrar behaviors/decorators genéricos y saltar o reportar con diagnóstico cuando no aplican.

When closing an open generic behavior or decorator for a handler, evaluate the generic constraints
against the closed request and response types (`class`, `struct`, `unmanaged`, `notnull`, `new()`,
and base/interface constraints, including constraints built from the behavior type parameters).
Non-applicable closures are skipped instead of emitted; applicable ones keep working.

**S6 - SourceGenerators `[ResultErrors]` validation.** Owner requirement:

> Validación de `[ResultErrors]`: placeholders del mensaje contra parámetros y códigos duplicados.

The generator reports a diagnostic for a message template whose placeholder is not a method
parameter (`RESULTGEN002`) and for a duplicate error code inside one `[ResultErrors]` type
(`RESULTGEN003`), while valid factories keep generating.

**S7 - SourceGenerators error code constants.** Owner requirement:

> Generación de constantes de códigos de error.

For every `[ResultErrors]` type the generator emits a partial part with
`public const string <MethodName>Code = "<code>";` for each generated factory (overloads sharing a
method name and code collapse to one constant; conflicting codes for one method name are reported
as `RESULTGEN004`). Constants are usable by consumers without repeating string literals.

**S8 - Analyzers inline Error factory rule.** Owner requirement:

> Analyzer que prohíba `Error.X("CODE", ...)` inline fuera de las factories generadas.

Add `RESULT009` (Warning) to `ResulTus.Analyzers`: a direct call to the `ResulTus.Error` factory
methods that take a code (`Failure`, `Validation`, `NotFound`, `Conflict`, `Unauthorized`,
`Forbidden`, `Timeout`, `Cancelled`, `Unexpected`) is reported in consumer code; generated
factories are excluded because generated code analysis stays disabled. `FromException` and `None`
are not reported. Update analyzer release tracking, the shipped globalconfig, descriptor tests and
docs.

**S9 - Resilience typed OnRetry.** Owner requirement:

> `OnRetry` con error tipado (o callback `OnRetry<TError>`) porque hoy `RetryAttempt.Error` es `null` para `Result<TSuccess, TError>`.

Add `RetryAttempt<TError>` with the typed error and `OnRetry<TError>(Action<RetryAttempt<TError>>)`
on the builder. A typed execution whose `TError` matches invokes the typed callback with the
failed typed error; other tiers and non-matching typed executions keep the existing untyped
callback behavior. Both slots are independent and each call replaces the callback in its own slot.

**S10 - Resilience options and configuration binding.** Owner requirement:

> Binding de options/configuración (`ResilienceOptions` + overload con `IConfigurationSection`/`IOptions<T>`) o decisión de mantenerlo en Arquitectura vía la factory de DI.

Add `ResilienceOptions` (nullable properties mirroring the builder settings) and
`ResiliencePolicyBuilder.Configure(ResilienceOptions)` in the core package, plus DI overloads
accepting `ResilienceOptions`, `IOptions<ResilienceOptions>` and `IConfigurationSection` for the
default, named and per-request registrations. Malformed option values throw the same
`ArgumentOutOfRangeException` as the builder. Direct dependency references stay limited to the
options/configuration abstractions needed by these overloads.

**S11 - Resilience per-TRequest scoping and stable 1.0.0.** Owner requirements:

> Definir si la policy nombrada compartida por DI es suficiente o hace falta scoping por `TRequest` (una sola policy compartiría circuit breaker/rate limit entre todos los requests del mediator).

> Versión estable `1.x`.

Decision: add generic `AddResiliencePolicy<TRequest>(...)` overloads that register the policy as a
keyed singleton under `typeof(TRequest)` (configuration delegate, factory and options variants), so
each request type can own its circuit breaker and rate limiter while the default/named policies
remain available. Move `ResulTus.Resilience` and `ResulTus.Resilience.DependencyInjection` to
1.0.0 with changelogs dated, baseline 0.2.0.

**S12 - Contracts async and DI rules.** Owner scope:

> - Reglas async con CancellationToken.
> - Reglas que puedan recibir servicios vía DI.

Add `IAsyncContractRule<T>` with `ValueTask<ContractRuleOutcome> TryValidateAsync(T value, CancellationToken cancellationToken)`
and `ContractRuleOutcome`; `[ContractRule]` accepts sync and async rules for the property type. A
contract with async rules generates `IContractAsyncValidator<T>` (`ValidateAsync` returning
`Result<T, ValidationErrors>`) in addition to the sync validator; async validation runs every sync
and async rule and honors cancellation. Rule types that need DI services are resolved by the DI
container through the generated validator constructor, with registration overloads accepting the
validator type; sync-only contracts keep the existing `Instance` shape.

**S13 - Contracts generic typed-result bridge.** Owner scope:

> - Bridge genérico de failure mapping para `Result<TSuccess, TError>` / `RequestError`: que el consumidor aporte su `Func<ValidationErrors, TResponse>` (el `RequestError` + `CommonErrors.ValidationError()` sigue siendo responsabilidad de Arquitectura, no del paquete).
> - Tests y docs del bridge; nada de paridad de reglas, localización ni códigos con FluentValidation.

Add registration helpers for `Result<TSuccess, TError>` requests where the consumer supplies the
error factory (`Func<ValidationErrors, TError>` or the full failure factory) for both an existing
validator instance and a DI-constructed validator type, with no `RequestError` type dependency in
ResulTus. Update Contracts docs and tests; FluentValidation parity stays out of scope.

**S14 - Verification.** Release build 0 warnings/0 errors; full solution tests green; API snapshots
updated via `scripts/ApiSnapshot` for the changed runtime/authoring surfaces; SnippetGate compiles
every documented block; DocFX 0 warnings/0 errors; AOT smoke still passes; local `dotnet pack`
succeeds for the bumped packages.

**S15 - Documentation and versions.** Update READMEs (root EN/ES, package READMEs), guides under
`docs/`, root and package changelogs, `ECOSYSTEM.md`, and bump each changed package to its next
SemVer (AspNetCore/Diagnostics 1.9.0, SourceGenerators/Analyzers 1.8.0,
Mediator.SourceGenerators 1.9.0, Contracts* 0.2.0, Resilience* 1.0.0) with baselines recorded.
Release tags remain a separate owner-approved step after merge.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | done | 41d6066 |
| T2 | S4 | inline | done | 12a6628 |
| T3 | S5 | inline | done | 95c283d |
| T4 | S6, S7, S8 | inline | done | bfa4cc8 |
| T5 | S9, S10, S11 | inline | done | a52d150 |
| T6 | S12, S13 | inline | done | ff4f587 |
| T7 | S14, S15 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Sube y después M3" closed Mapper 1.0.0. Owner then sent the
updated Arquitectura adoption matrix ("Actualizado con `ResulTus.Mapper` 1.0.0 ya publicado. Para
que entren en Arquitectura, esto es lo que **falta** en ResulTus:") and asked "Mira a ver todo esto
lo hacemos en una sola PR del tirón". After the gap map, the owner confirmed the Contracts scope:
"Dejamos para luego fluentvalidations, comienza con el resto" and:

> Sí: Contracts entra solo con el bridge genérico + reglas async/DI, y Arquitectura sigue con FluentValidation. No perseguir paridad completa con FluentValidation.

**L2 - Implementation and verification evidence (2026-12-23).** Feature branch
`feat/arquitectura-adoption-gaps`; work-unit commits 41d6066 (AspNetCore), 12a6628
(Diagnostics), 95c283d (Mediator.SourceGenerators), bfa4cc8 (SourceGenerators + Analyzers),
a52d150 (Resilience + DI) and ff4f587 (Contracts*). Decisions recorded during implementation:
Contracts DI rules use an explicit `ContractRuleAttribute.Inject = true` (existing rules without a
parameterless constructor remain `RESULTCONTRACT005`); async contracts generate
`IContractAsyncValidator<T>` only; nested contracts requiring injected rules report
`RESULTCONTRACT008`; Resilience typed and untyped `OnRetry` slots are independent; configuration
section overloads are annotated with `RequiresUnreferencedCode`/`RequiresDynamicCode` because
configuration binding uses reflection. P3 packages and FluentValidation parity remain out of scope.
Verification: Release build 0 warnings/0 errors; full solution `dotnet test` exit 0; SnippetGate
42 documents/241 blocks; DocFX 0 warnings/0 errors; AotSmoke all assertions passed; local
`dotnet pack` produced 1.9.0/1.8.0/1.0.0/0.2.0 packages for every changed package; ApiCompat
snapshots updated for AspNetCore, Diagnostics, Resilience, Resilience.DependencyInjection,
Contracts and Contracts.Mediator.
