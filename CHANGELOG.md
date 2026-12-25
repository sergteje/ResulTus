# Changelog

All notable changes to ResulTus are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project
follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html). A `0.x` version, as SemVer
defines it, means the public API may still change between minor releases.

## [Unreleased]

### Added

- **Compiler package compatibility.** Document the separate Roslyn 5.12 / .NET 11 SDK requirement
  and validate all six compiler packages from the local NuGet feed, including the supported
  runtime target matrix and diagnostics for unsupported stock compilers.

- **Arquitectura adoption gaps.** `ResulTus.AspNetCore` 1.9.0 adds validation-selector overloads on
  the 204/201/202 helpers, value-driven `Location` factories and `ValidationErrors` problem
  helpers; `ResulTus.Diagnostics` 1.9.0 adds custom activity tags and `ActivityKind`;
  `ResulTus.Mediator.SourceGenerators` 1.9.0 evaluates generic constraints when closing open
  behaviors; `ResulTus.SourceGenerators` 1.8.0 validates `[ResultErrors]` templates and duplicate
  codes and emits error code constants; `ResulTus.Analyzers` 1.8.0 adds `RESULT009` for inline
  `Error` factories; `ResulTus.Resilience` and its DI package reach 1.0.0 with typed `OnRetry`,
  options/configuration binding and per-request policies; `ResulTus.Contracts*` 0.2.0 adds async
  and DI rules plus a generic typed-result failure bridge.
- **Mapper benchmarks.** `tests/ResulTus.Benchmarks` adds measured flat, nested+collection,
  flattening and dictionary mapping comparisons against Mapster 10.0.16 and hand-written code, with
  two confirmed runs recorded in `docs/performance.md`; Mapster is benchmark-only.
- **Mapper enum and string conversions.** `ResulTus.Mapper.SourceGenerators` adds built-in
  `enum` → `string` (`ToString`) and `string` → `enum` (`Enum.Parse<TEnum>`) conversions with
  nullable variants.
- **Mapper public fields and nullable source.** `ResulTus.Mapper.SourceGenerators` maps public
  instance fields alongside properties (including flattening, dotted paths, conditions and
  inheritance), handles `init`/`required` targets, and returns `null` for a nullable reference
  source mapped to a nullable target.
- **Mapper dictionaries and sets.** `ResulTus.Mapper.SourceGenerators` maps
  `Dictionary`/`IDictionary`/`IReadOnlyDictionary` targets from dictionaries or `KeyValuePair`
  sequences, adds `HashSet`/`ISet`/`IReadOnlySet` collection targets, and replaces LINQ-based
  collection generation with pre-sized loop helpers.
- **Mapper flattening and source paths.** `ResulTus.Mapper.SourceGenerators` flattens nested source
  property paths up to four segments for target properties and constructor parameters, accepts
  dotted `[MapProperty]` source paths, generates null-safe `?.` access and reports `RESULTMAP007`
  for ambiguous flattened paths.
- **Resilience DI policy factory registration.**
  `ResulTus.Resilience.DependencyInjection` adds `AddResiliencePolicy(factory)` and
  `AddResiliencePolicy(name, factory)` over `Func<IServiceProvider, ResiliencePolicy>` so a
  composition root can build policies lazily from its own settings without adding a configuration
  dependency to the package.
- **Resilience `OnRetry` hook.** `ResulTus.Resilience` adds
  `ResiliencePolicyBuilder.OnRetry(Action<RetryAttempt>)` and `RetryAttempt` so consumers observe
  every retry's failed attempt, next attempt, maximum, delay and failed `Error` (null for typed
  executions) before the delay runs.
- **Testing async assertions.** `ResulTus.Testing` adds `ShouldSucceedAsync`/`ShouldFailAsync` for
  `Task<Result<...>>` and `ValueTask<Result<...>>` receivers on every tier, plus a typed-error
  describer overload for `ShouldSucceed`.
- **FluentValidation multi-validator aggregation.** `ResulTus.Validation.FluentValidation` adds
  `ValidateAll`/`ValidateAllAsync`/`ValidateAllValueTaskAsync` over `IEnumerable<IValidator<T>>`,
  aggregating every validator's issues in order while preserving fields, messages, codes and
  duplicates.
- **AspNetCore typed results, success shapes and typed filter.** `ResulTus.AspNetCore` adds typed
  `Result<TSuccess, TError>` conversions taking `Func<TError, Error>`, custom status and
  validation selectors, `ToNoContent*`/`ToCreated*`/`ToAccepted*`/`ToProblem*` success-shape helpers
  for Minimal APIs and MVC, and `WithResultMapping<TSuccess, TError>(errorSelector)`.

### Fixed

- **ResulTus.SourceGenerators.** Keep generated files distinct for containers of different
  generic arities. Diagnose unsupported generic factory methods with RESULTGEN001.

## [1.8.0] - 2026-12-22

### Added

- **Mediator wrapped-response behaviors and decorators.** Open generic pipeline behaviors and
  handler decorators may use a response template built from their remaining type parameters, for
  example `IPipelineBehavior<TRequest, Result<TSuccess, TError>>` or
  `IPipelineBehavior<TRequest, Result<TSuccess>>`. The generator matches each template against the
  handler's response shape, closes the component with the matched type arguments and skips
  handlers whose response does not match, keeping the dispatcher reflection-free.
- **Logging typed and ValueTask overloads.** `ResulTus.Logging` adds `Result<TSuccess, TError>`
  overloads taking a `Func<TError, Error>` projector for every verb on synchronous and `Task`
  sources, plus `*ValueTaskAsync` overloads for unit, generic and typed results.
- **Diagnostics typed and ValueTask overloads.** `ResulTus.Diagnostics` adds
  `TimedResult<TSuccess, TError>`, `Measure`/`MeasureAsync` typed overloads taking
  `Func<TError, Error>`, `MeasureValueTaskAsync` for unit/generic/typed operations, and
  `ResultMetrics.RecordOutcome(bool, ErrorType, TimeSpan)`.

## [1.7.0] - 2026-12-20

### Added

- **Mediator multi-assembly aggregation.** A composition root discovers public handlers and
  pipeline behaviors in referenced assemblies that reference `ResulTus.Mediator` through Roslyn
  metadata symbols at compile time and emits one internal dispatcher for all of them, so handler
  libraries and the application coexist without generated type-name collisions. No runtime
  reflection or assembly scanning is added.
- **Mediator notifications.** `INotification`, `INotificationHandler<TNotification>` and
  `IMediator.Publish<TNotification>` fan out sequentially to every handler in deterministic
  full-type-name order; zero handlers is a no-op; handlers are resolved once per mediator and
  registered by `AddResulTusMediator`.
- **Mediator streaming.** `IStreamRequest<TResponse>`, `IStreamRequestHandler<TRequest, TResponse>`
  and `IMediator.CreateStream<TResponse>` return `IAsyncEnumerable<TResponse>` through a closed
  generated wrapper, with `RESULTMED004` for a stream request without a handler.
- **Mediator decorators.** `IHandlerDecorator<TRequest, TResponse>` with `[HandlerDecorator(order)]`
  wraps the handler innermost, after pipeline behaviors, resolved from DI and registered with the
  mediator in deterministic order.

## [1.6.0] - 2026-12-19

### Added

- **`ResulTus.Mediator` and `ResulTus.Mediator.SourceGenerators` — a reflection-free mediator.**
  Requests implement `IRequest<TResponse>`, handlers implement `IRequestHandler<TRequest, TResponse>`
  and return `ValueTask<TResponse>`; an incremental source generator closes every handler pipeline
  at compile time and emits `GeneratedMediator` plus
  `AddResulTusMediator(IServiceCollection, ServiceLifetime = Scoped)`, with no reflection,
  `MakeGenericType`, `Activator`, `typeof` lookups or assembly scanning. Behaviors implement
  `IPipelineBehavior<TRequest, TResponse>` (closed or open generic), run in ascending
  `[PipelineBehavior(order)]` with short-circuit support, and a synchronously-completing dispatch
  allocates 0 B for class and struct requests (`Send<TRequest, TResponse>` avoids boxing the
  latter). Compile-time diagnostics `RESULTMED001` (no handler), `RESULTMED002` (duplicate handler)
  and `RESULTMED003` (unsupported component shape) fail the build. The generator ships under
  `analyzers/dotnet/roslyn5.12/cs`; Roslyn 5.12.0 is the minimum compiler. Handlers and behaviors
  resolve once per mediator instance, so the `IMediator` registration lifetime governs the whole
  pipeline.

## [1.5.0] - 2026-12-01

### Added

- **`TryAsync` and `TryValueTaskAsync` take a `Func<Exception, Error>` mapper.** The four overloads
  (`TryAsync<T>`, `TryAsync`, `TryValueTaskAsync<T>`, `TryValueTaskAsync`) mirror the synchronous
  `Try(action, map)` shape, so an asynchronous boundary classifies its own exception while it still
  holds the instance: a repository can map `SqlException.Number` to a specific code instead of
  collapsing every failure into `Error.FromException`. The mapper receives the original exception and
  runs exactly once; it is never invoked on success. Cancellation keeps its rule: an
  `OperationCanceledException` is rethrown and never reaches the mapper, and an already-cancelled
  token throws before the delegate starts. `map` is null-checked with
  `ArgumentNullException.ThrowIfNull`, like the synchronous overloads.

## [1.4.0] - 2026-11-27

### Added

- **`Result<TSuccess, TError>` exposes `TryGetValue` and `TryGetError`.** The typed tier now offers
  `TryGetValue(out TSuccess? value)`, `TryGetValue(out TSuccess? value, out TError? error)` and
  `TryGetError(out TError? error)`, so a caller reads the outcome without deconstructing or matching.
  The shape mirrors `Result<T>` and keeps the same zero-allocation inline layout.
- **`IResultOutcome` gives infrastructure a non-generic view of a result.** `Result` and `Result<T>`
  implement the interface (`IsSuccess`, `ResultType`, `TryGetError`), so a generic pipeline behavior
  or a logger can inspect a result whose success value type is unknown at compile time. The typed
  `Result<TSuccess, TError>` tier stays out on purpose: its error type is not necessarily `Error`.
- **`ResulTus.Logging` logs an `IResultOutcome`.** `LogSuccess`, `LogFailure` and both `LogAll`
  overloads accept the non-generic view, using `ResultType` for the structured field, so a generic
  mediator behavior can log results in one place instead of switching on the concrete type.

## [1.3.0] - 2026-11-17

### Added

- **`ResulTus.Serialization` converts the typed tier `Result<TSuccess, TError>`** through the
  existing `AddResulTusConverters()` call, with the same strict wire format as `Result<T>`
  (`isSuccess` plus `value` or `error`) and the error written by the converter registered for
  `TError`. The public `ResultJsonConverter<TSuccess, TError>` adds a `JsonTypeInfo<TSuccess>` /
  `JsonTypeInfo<TError>` constructor, so a Native AOT application never reflects over the payload.
  Because the factory now claims `Result<TSuccess, TError>`, a consumer that registers its own
  converter for that type *after* calling `AddResulTusConverters()` gets the built-in one; register
  it before the call, or skip the extension, to keep a custom converter.
- **`ResulTus.Diagnostics` reports metrics next to its traces.** `ResultMetrics` publishes a
  `System.Diagnostics.Metrics` meter named `ResulTus`, versioned after the assembly, with an outcome
  counter (`resul_tus.result.outcomes`, `{result}`) and a duration histogram
  (`resul_tus.result.duration`, seconds). `Measure` and `MeasureAsync` record both instruments, and
  `Record(bool isSuccess, Error error, TimeSpan elapsed)` is the same measurement for a result a
  caller already holds. Tags are bounded by construction — `outcome` (`success` / `failure`) and, on
  failure, `error_type` with the `ErrorType` name — and never carry the free-form `Error.Code`,
  whose cardinality is unbounded; the tag sets are built once for the process, so a measurement
  allocates nothing. Subscribe with `AddMeter("ResulTus")`.
- **`ResulTus.AspNetCore` converts a Minimal API handler's result with an endpoint filter.**
  `WithResultMapping()` handles a unit `Result` and `WithResultMapping<TSuccess>()` handles
  `Result<TSuccess>`, each adding the matching `IEndpointFilter` (`ResultEndpointFilter` and
  `ResultEndpointFilter<TSuccess>`) to the route, so a handler returns the result itself instead of
  calling `ToHttpResult()`. The filters are closed at compile time and use no reflection, which keeps
  the assembly AOT-compatible and trimming-safe, they produce exactly what the direct `ToHttpResult()`
  call produces, and they return any other value — an `IResult`, a DTO, a string, `null`, a result
  over a different success type — untouched. `Result<TSuccess, TError>` stays out of scope: the error
  type is the policy that maps it to a status, and `ResulTus.Validation` bridges its own tier
  explicitly.
- **`ResulTus.Collections` gains the streaming half of its async tier.** `SequenceAsync` over
  `IAsyncEnumerable<Result<T>>`, `TraverseAsync` over `IAsyncEnumerable<TSource>` with a
  `Func<TSource, CancellationToken, Task<Result<TOut>>>` mapper, and `PartitionAsync` over
  `IAsyncEnumerable<Result<T>>` mirror `Sequence`, `Traverse` and `Partition`: same order, same
  first-failure short-circuit (except in `PartitionAsync`, which consumes the whole stream), same
  exactly sized result, and `PartitionAsync` returns copies of its rented `ArrayPool` buffers rather
  than the buffers themselves. The token reaches the source through `WithCancellation` and the
  `TraverseAsync` mapper, and cancellation rethrows `OperationCanceledException` instead of becoming
  a failed result, even when the source ignores the token.
- **`ResulTus.Analyzers` reports the two ways an asynchronous result loses its outcome.**
  `RESULT007` fires when a `Task<Result<...>>` or `ValueTask<Result<...>>` is produced as an
  expression statement and never awaited; `RESULT008` fires when an `await` used as a whole
  expression statement produces a `Result` that is then thrown away. Both are `Warning`s in the
  `Reliability` category, and both stay silent on the explicit acknowledgements:
  `_ = CallAsync();`, `_ = await CallAsync();`, an assigned, returned, matched or deconstructed
  result, and any awaitable whose payload is not a ResulTus result.

## [1.2.0] - 2026-11-17

### Added

- **`Result.TryAsync` and `Result.TryValueTaskAsync`** capture a non-cancellation exception from an
  asynchronous delegate as a failure and rethrow `OperationCanceledException`, so an asynchronous
  boundary keeps returning a `Result` without losing the rule that cancellation is control flow.
  They mirror the synchronous `Try` overloads for `Task` and `ValueTask` sources.

### Fixed

- **`Partition` no longer leaks a pooled buffer** when the second `ArrayPool` rent throws: the
  failure buffer is now rented inside the guarded region and returned only when it was rented.
- **`ValidationErrors` copies its issues on construction**, so mutating the source list after the
  failure exists cannot change it.
- **`Match` throws `ArgumentNullException`** for a `null` callback on all three overloads, instead
  of a branch-dependent `NullReferenceException`.

## [1.1.1] - 2026-11-12

### Changed

- **Every package ships its own focused README** — the 13 packable packages carry a per-package
  README (`src/<Package>/README.md`) packed into the `.nupkg`, instead of the shared canonical
  root README. Each readme documents only the shipped API of its package, links to the repository
  with absolute GitHub URLs so they resolve on nuget.org, and every snippet compiles against the
  real sources. The root README stays the canonical entry point; its packages table now links
  each package's readme.

### Fixed

- **The Roslyn components activate on install** — `ResulTus.Analyzers` and
  `ResulTus.SourceGenerators` packed their assemblies under `lib/`, which NuGet treats as a plain
  assembly reference, so installing either package alone loaded no analyzer and no generator. Both
  now ship under `analyzers/dotnet/roslyn4.14/cs/`; verified with consumer smoke tests against the
  packed packages (a discarded result reports `RESULT001`; an `[ErrorFactory]` member is generated
  and runs).
- **`docs/httpclient.md` snippet and target-framework claim** — the transport-failure example used
  `(int)error.Status!`, which does not compile because `Status` is `HttpStatusCode?`; it now
  unwraps the nullable. The guide stated the adapter targets `net8.0` only; it states the shipped
  `net8.0`–`net11.0` matrix. All nine statement blocks of the guide compile against the real
  sources.

## [1.1.0] - 2026-11-12

### Added

- **Target `net11.0`** — the eleven production libraries multi-target `net8.0` / `net9.0` /
  `net10.0` / `net11.0`; the analyzers and the source generator stay `netstandard2.0`. Net8
  consumers are unaffected (the TFM group is additive; removing one would be a breaking change).

## [1.0.0] - 2026-11-10

The stable contract. From this version on, the public surface is the committed snapshot under
`tests/ResulTus.ApiCompat.Tests/PublicApi`: a member that added, changed or disappeared without
a `MAJOR` version bump fails CI by design. The rules live in
[`odd/specs/versioning.md`](odd/specs/versioning.md).

### Added

- **The public-API contract** — the surface of every shipped assembly is snapshotted per file
  under `tests/ResulTus.ApiCompat.Tests/PublicApi` and enforced per commit:
  `tests/ResulTus.ApiCompat.Tests` re-derives it by reflection and diffs until the change is
  deliberately reviewed and the snapshot regenerated with
  `dotnet run --project scripts/ApiSnapshot -- --write`.
  The versioning strategy — the 0.x freedom, the 1.0 promise, the `[Obsolete]` deprecation
  ladder, the same-tag-per-package rule — lives at `odd/specs/versioning.md`.
- **CI coverage gate at 90% lines per package** — `ci.yml` runs a `coverage-gate` job over each
  dedicated test project, scopes counts to the package's own module and fails below 90% lines.
  Measured at the cut: Core/AspNetCore/Testing/Logging/Diagnostics/Validation/FluentValidation
  and the source generator sit at or near 100%, Collections 98.53%, Extensions 98.64%,
  Serialization 96.93%, HttpClient 93.21% (the minimum).
- **README badges** — CI status, NuGet downloads and the current package version at the top of
  both README editions, next to the brand mark.
- **Coverage lift to the contract level** — the IEnumerable overload family of Collections, the
  validation bridge of AspNetCore, the problem model edges of HttpClient and the exception
  surface of Testing are pinned by Given/When/Then tests.

### Fixed

- **HttpClient extension members compare by content** — `HttpProblemDetails` equality read
  `JsonElement` references rather than parsed content, so two documents parsed separately with
  identical members compared unequal. Equality and hashing now use content per the parsed
  document, and the problem parser rejects a non-integer `status` member with the documented
  `JsonException` instead of an escaped `InvalidOperationException`.

### Changed

- **Multi-targeting net8.0 / net9.0 / net10.0** — the eleven production libraries compile and
  package for the three runtimes (the analyzers and the source generator keep
  `netstandard2.0`); `Directory.Build.props` no longer pins a single `TargetFramework`.

## [0.0.3] - 2026-11-10

### Changed

- **Multi-targeting net8.0 / net9.0 / net10.0** — all eleven production libraries now compile and
  package for the three runtimes (the analyzers and the source generator keep `netstandard2.0`);
  `Directory.Build.props` no longer pins a single `TargetFramework`. Both README editions state
  the targets, and the release workflow also mirrors the packages to GitHub Packages
  (`GITHUB_TOKEN`, `.nupkg` only) so they appear on the repository's Packages tab.

### Added

- **CI/CD** — GitHub Actions (`ci.yml` build+suite on push/PR, `release.yml` NuGet publish on
  tags, `aot-smoke` Native AOT publish-and-run) with the packaging identity (icon, readme, tags)
  and the owner's brand suite v2.0 recorded in the same body.
- **Incremental source generator pipeline** — `ErrorFactoryGenerator` no longer groups every
  candidate with `Collect()`: each `[ErrorFactory]` declaration flows on its own into the report
  and emit steps, so editing one declaration re-runs only that candidate's stage. The caching
  contract (candidates and diagnostics compare by content; `Location` decomposed into file, span
  and line positions) is pinned by `IncrementalCachingContractTests`.
- **Analyzer false-positive battery** — six curated silent-expectation sources (lookalike `Result`
  types in user namespaces, `Nullable<T>.GetValueOrDefault`, ordinary tuple discards, third-party
  identity binds, nested lookalikes, stateful `Ensure` predicates) pin the analyzers' symbol
  gates: code that a name-based search would mistake for misuse must never reach a complaint.
- **Benchmark charter generation columns** — the creation and matching comparison tables publish
  the `Gen0` column quoted from the stored run artifacts, with the rule stated that
  `Gen1`/`Gen2` were zero in every measured run and their column absence is the record.

### Changed (collection probes)

- The Collections allocation probes measure warmup and window on a dedicated thread, so residue
  from the test host's scheduling queues can no longer masquerade as library allocation under
  `-c Release`.

### Added

- **Incremental source generator pipeline** — `ErrorFactoryGenerator` no longer groups every
  candidate with `Collect()`: each `[ErrorFactory]` declaration flows on its own into the report
  and emit steps, so editing one declaration re-runs only that candidate's stage. The
  caching contract (candidates and diagnostics compare by content; `Location` decomposed into
  file, span and line positions) is pinned by `IncrementalCachingContractTests`; all generated
  behavior is covered by the existing 50 generator tests.

### Changed

- **Benchmark charter generation columns** — the creation and matching comparison tables in
  `docs/performance.md` now publish the `Gen0` column quoted from the stored run artifacts, with
  the rule stated that `Gen1`/`Gen2` were zero in every measured run and their column absence is
  the record.
- **Collections allocation probes** measure warmup and window on a dedicated thread, so residue
  from the test host's scheduling queues can no longer masquerade as library allocation under
  `-c Release`. (Changes no library behavior; the probes were the only readers of their own
  measurements.)

### Added (analyzers)

- **Analyzer false-positive battery** — six curated silent-expectation sources (lookalike `Result`
  types in user namespaces, `Nullable<T>.GetValueOrDefault`, ordinary tuple discards, third-party
  identity binds, nested lookalikes, stateful `Ensure` predicates) pin the analyzers' symbol gates:
  code that a name-based search would mistake for misuse must never reach a complaint.

## [0.0.2] - 2026-11-10

### Added

- **CI/CD** — GitHub Actions: a `ci.yml` job builds the solution and runs the full test suite on
  every push to `main` and on every pull request, a `release.yml` job builds, tests and publishes
  to NuGet on every new `v*` tag, and a Native AOT job publishes and runs the AOT smoke
  application both trimmed and natively on `windows-latest` (CI run `42653755212`, both jobs
  green) — the publish-and-run proof the 0.0.1 notes could not make. `samples/AotSmoke` is the
  checked-in guard: its only serializer surface compiles through the AOT-safe
  `ResultJsonConverter<T>(JsonTypeInfo<T>)` route, and the repo's own analyzers reject anything
  else with `IL2026`/`IL3050`.- **Async parity across the three tiers** — the typed tier (`Result<TSuccess, TError>`) gained
  its own `Task`/`ValueTask` pipeline operators (`Map`, `Bind`, `MapError`, `Ensure`, `Recover`,
  `Tap`/`OnSuccess`, `OnFailure`, `Switch`, `Match`, `Finally`), and the unit and value tiers
  gained the missing error-side terminals (`MapErrorAsync`, `OnFailureAsync`, `SwitchAsync`) plus
  the `Ensure` error-factory shapes. Cancellation-aware delegates match the existing shapes; a
  cancelled token surfaces as `OperationCanceledException`, never as a failure. The typed tier
  keeps one `Ensure` shape, documented in the API surface and in both README editions. Every
  synchronization twin's semantics are pinned by `CrossTierSemanticsTests` (Task/ValueTask/sync
  parity on success and failure paths, plus null and cancelled batteries) — the battery also
  caught and fixed a divergence in the first `OnFailureAsync` implementation.
- **Packaging** — the package icon and the canonical README are carried inside every `nupkg`
  (`PackageIcon`, `PackageReadmeFile`), and search tags were added to the shared metadata.
- **Brand identity** — the official mark, the dark/light/print variants and the usage guidelines
  live in `assets/branding/`, supplied as owner artwork (brand suite v2.0), packaged as the icon
  and consumed by both README editions.

### Verified

- **Trimming and Native AOT** are run-verified in CI (`aot-smoke`, run `42653755212`, green): a
  console application published both trimmed and natively executes the core result types plus the
  AOT-safe System.Text.Json surface, passing every assertion. Both README editions carry the
  runtime-compatibility section; the 0.0.1 notes' "not proven by a publish-and-run result" is
  superseded by this release.

## [0.0.1] - 2026-11-08

First versioned release. Thirteen packages, one result type shared by all of them.

### Added

- **`ResulTus`** — `Result`, `Result<T>`, `Result<TSuccess, TError>`, `Error` and `ErrorType` as
  inline `readonly record struct` types. Zero heap allocation on the success path and on the
  failure path, including a failure built from a unique, uncached message. `Error` is 24 bytes,
  `Result<int>` is 32 bytes and the generic tier is 13 bytes with a reference-free error; the
  32-byte default tier is the documented price of the inline error
  ([decision 001](docs/decisions/001-result-struct-size.md)).
- **`ResulTus.Extensions`** — `Map`, `Bind`, `Ensure`, `Recover`, `MapError`, `Tap`, `Finally` and
  `Switch` for the unit, `Result<T>` and generic tiers; `Task`/`ValueTask` overloads with
  cancellation for the unit and `Result<T>` pipeline operators at this tag (the typed tier's async
  operators land in 0.0.2); and the value, nullable and exception conversions.
- **`ResulTus.Collections`** — `Traverse`, `Sequence`, `Fold`, `Partition`, `FirstFailure`,
  `Combine` and the inspection queries over arrays, lists, read-only lists and `IEnumerable<T>`,
  plus the asynchronous `WhenAll` and `WhenAny`.
- **`ResulTus.Logging`** — `ILogger` extensions that hand the provider named fields
  (`ResultType`, `IsSuccess`, `ErrorType`, `ErrorCode`, `ErrorMessage`) instead of a rendered
  string, with no allocation while the log level is disabled.
- **`ResulTus.Serialization`** — `System.Text.Json` converters for `Result<T>`, `Error` and
  `ErrorType` over a fixed wire format (`isSuccess`, `value`, `error`) that ignores naming
  policies, plus strict reading that rejects numeric tokens and unknown `ErrorType` names.
- **`ResulTus.Diagnostics`** — opt-in timing and tracing through one `ActivitySource` and one
  `DiagnosticListener`, silent and allocation-free when nothing listens.
- **`ResulTus.AspNetCore`** — `ToActionResult`, `ToHttpResult`, `ErrorType`-to-status mapping and
  RFC 9457 ProblemDetails.
- **`ResulTus.HttpClient`** — `SendResultAsync` returning `Result<TSuccess, HttpClientError>`, with
  typed failure kinds and caller cancellation kept as control flow.
- **`ResulTus.Validation`** and **`ResulTus.Validation.FluentValidation`** — structured
  `ValidationErrors`/`ValidationIssue`, a DataAnnotations adapter and an `IValidator<T>` adapter.
- **`ResulTus.Analyzers`** — `RESULT001` through `RESULT006`, treating result misuse as build
  diagnostics.
- **`ResulTus.SourceGenerators`** — `[ResultErrors]`/`[ErrorFactory]` error factories, with
  `RESULTGEN001` for declarations the generator cannot emit.
- **`ResulTus.Testing`** — framework-independent `ShouldSucceed`/`ShouldFail` assertions.
- **Documentation** — `README.md` and `README.es.md` at parity, `docs/performance.md` as the
  measured charter every number in the README links to, `docs/httpclient.md`, and the
  [`result-core` specification](odd/specs/result-core.md).

### Notes

- No CI yet: the repository has no workflow, so build and test run locally
  (`dotnet build ResulTus.slnx`, `dotnet test ResulTus.slnx`).
- Trimming and Native AOT compatibility are designed and annotated, not proven by a published
  publish-and-run result.
- Benchmarks are reproducible through `tests/ResulTus.Benchmarks/`; every recorded number and its
  measurement stamp live in [`docs/performance.md`](docs/performance.md).

[Unreleased]: https://github.com/sergteje/ResulTus/compare/v1.7.0...HEAD
[1.7.0]: https://github.com/sergteje/ResulTus/compare/v1.6.0...v1.7.0
[1.6.0]: https://github.com/sergteje/ResulTus/compare/v1.5.0...v1.6.0
[1.5.0]: https://github.com/sergteje/ResulTus/compare/v1.4.0...v1.5.0
[1.4.0]: https://github.com/sergteje/ResulTus/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/sergteje/ResulTus/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/sergteje/ResulTus/compare/v1.1.1...v1.2.0
[1.1.1]: https://github.com/sergteje/ResulTus/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/sergteje/ResulTus/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/sergteje/ResulTus/releases/tag/v1.0.0
[0.0.3]: https://github.com/sergteje/ResulTus/releases/tag/v0.0.3
[0.0.2]: https://github.com/sergteje/ResulTus/releases/tag/v0.0.2
[0.0.1]: https://github.com/sergteje/ResulTus/releases/tag/v0.0.1
