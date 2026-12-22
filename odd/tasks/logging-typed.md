# ResulTus.Logging typed results and ValueTask

**Objective.** Give `ResulTus.Logging` first-class overloads for the typed result tier
(`Result<TSuccess, TError>`) and for `ValueTask<Result<...>>`, so a Mediator behavior in Arquitectura
can log typed failures without fabricating an artificial `Result.Failure(Error)` and without wrapping
handlers that return `ValueTask`. The projectors take `Func<TError, Error>`; the core type contract
stays unchanged.
**Branch.** `feat/logging-typed`
**Delivery.** Additive API on the existing `ResulTus.Logging` package (independent SemVer; release
preparation keeps `<Version>`/baseline handling for the owner). No new dependency, no new package;
push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Logging.Tests/ResulTus.Logging.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Logging` keeps targeting `net8.0;net9.0;net10.0;net11.0`
with trimming/AOT enabled and the same `Microsoft.Extensions.Logging.Abstractions` dependency. All
existing `Result`, `Result<T>`, `IResultOutcome` and `Task` overloads keep their signatures and
behavior. The new surface is additive and XML-documented.

**S2 - Synchronous typed overloads.** `ResultLoggingExtensions` exposes, for
`Result<TSuccess, TError>` with `Func<TError, Error> errorSelector`:
`LogSuccess`, `LogFailure`, `LogError`, `LogWarning`, `LogInformation`, `LogAll` (default levels) and
`LogAll(Func<Error, LogLevel> levelSelector)`. Each returns the same typed result. `logger`,
`errorSelector` and `levelSelector` are validated up front (`ArgumentNullException`); neither
selector is invoked on success. Outcome-specific methods write only for their outcome (`LogSuccess`
only on success; `LogFailure`/`LogError`/`LogWarning`/`LogInformation` only on failure). On failure
the projected `Error` supplies the structured `ErrorType`, `ErrorCode` and `ErrorMessage` fields and
is passed to `levelSelector`; `ResultType` is the success type name; the optional message replaces
the rendered text. `LogAll` writes once (Debug on success, Error/selected level on failure).

**S3 - Typed Task async overloads.** `ResultLoggingAsyncExtensions` exposes the same seven verbs as
`*Async` for `Task<Result<TSuccess, TError>>` with `Func<TError, Error>` (and `levelSelector` on
`LogAllAsync`). Each validates its arguments (`task`, `logger`, selectors), awaits the task exactly
once, logs through the synchronous typed overload and returns the awaited typed result untouched.

**S4 - ValueTask async overloads.** A new extension class exposes the same seven verbs as
`*ValueTaskAsync` for `ValueTask<Result>`, `ValueTask<Result<T>>` and
`ValueTask<Result<TSuccess, TError>>` (with `Func<TError, Error>` and the `LogAllValueTaskAsync`
selector overload). Each validates `logger` and selectors, awaits the value task exactly once, logs
through the matching synchronous overload and returns the awaited result untouched. The existing
`Task` overloads are not replaced.

**S5 - Verification.** Tests exercise every new method through the public API with a recording
logger: success/failure/no-op behavior, selector not invoked on success, projected error fields,
`ResultType`, custom message, typed/unit result preserved, null logger/task/selector validation, and
disabled-level short-circuit. The new code reaches the package coverage gate (>=90%; expected 100%).
Release build, full solution tests, ApiCompat snapshot, SnippetGate and DocFX stay green.

**S6 - Documentation.** `src/ResulTus.Logging/README.md` and `docs/observability.md` document the
typed and `ValueTask` overloads with compiled snippets; `src/ResulTus.Logging/CHANGELOG.md` records
the additive change under `[Unreleased]` (release preparation moves it to its version); root
changelog mentions the additive Logging change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4 | inline | done | 428de5e |
| T2 | S5 | inline | done | 428de5e |
| T3 | S5, S6 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "Por cual empezamos?" → "Adelante" — start the typed/ValueTask
work for Arquitectura's LoggingBehavior with `ResulTus.Logging`, following the proposal to remove the
artificial `Result.Failure` workaround and use `Func<TError, Error>` projectors.

**L2 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the new typed/ValueTask tests
were written first and failed RED as missing-API compile errors (CS1929/CS1061 on the new extensions);
the implementation made the focused suite GREEN 60/60 on net8/9/10/11. Release build 0 warnings/0
errors; full solution tests green (exit 0); ApiCompat 19/19 with the updated `ResulTus.Logging`
snapshot; `ResulTus.Logging` coverage 99.71% lines (680/682, gate >=90%); SnippetGate 42
documents/216 blocks; DocFX 0 warnings/0 errors.

**L3 - Release preparation (2026-12-22).** Owner requested publishing the package. `ResulTus.Logging`
moves to `<Version>1.8.0</Version>` with baseline `1.7.0` and the package changelog section
`[1.8.0] - 2026-12-22`; local `dotnet pack` produced the `1.8.0` nupkg/snupkg; release tag
`ResulTus.Logging-v1.8.0`.
