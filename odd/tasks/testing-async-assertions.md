# ResulTus.Testing async assertions

**Objective.** Add asynchronous assertion helpers to `ResulTus.Testing` for `Task<Result<...>>` and
`ValueTask<Result<...>>` receivers, plus an optional describer for the typed tier's failure message,
so Arquitectura tests can assert on `ValueTask` handlers directly instead of unwrapping the result
by hand. The package stays framework-agnostic: no test framework or assertion library reference.
**Branch.** `feat/testing-async-assertions`
**Delivery.** Additive API on the existing `ResulTus.Testing` package (independent SemVer; release
preparation keeps `<Version>`/baseline handling for the owner). No new dependency, no new package;
push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Testing.Tests/ResulTus.Testing.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Testing` keeps targeting
`net8.0;net9.0;net10.0;net11.0` with trimming/AOT enabled and the same `ResulTus` reference and no
test-framework or assertion-library dependency. The existing synchronous `ShouldSucceed`/`ShouldFail`
helpers and `ResultAssertionException` keep their signatures and behavior. The new surface is
additive and XML-documented.

**S2 - Task and ValueTask assertions.** `ResultAssertions` exposes, for every tier, an awaited pair
over `Task` and over `ValueTask`:
`ShouldSucceedAsync`/`ShouldFailAsync` for `Task<Result>`/`ValueTask<Result>`,
`ShouldSucceedAsync<T>`/`ShouldFailAsync<T>` for `Task<Result<T>>`/`ValueTask<Result<T>>`, and
`ShouldSucceedAsync<TSuccess, TError>`/`ShouldFailAsync<TSuccess, TError>` for the typed tier. Each
awaits its receiver exactly once and then applies the matching synchronous helper, returning the
same payload (receiver, success value or error). A `null` `Task` receiver throws
`ArgumentNullException`; a `ValueTask` receiver cannot be null and a defaulted `ValueTask` behaves
like the defaulted result it carries. If awaiting the receiver itself throws (a faulted task or a
cancellation), that exception propagates unchanged instead of becoming a
`ResultAssertionException`.

**S3 - Typed error describer.** `ResultAssertions` exposes
`ShouldSucceed<TSuccess, TError>(this Result<TSuccess, TError> result, Func<TError, string>
describe)` plus `ShouldSucceedAsync` overloads with the same describer for `Task` and `ValueTask`
receivers. The describer renders the typed error inside the
`ResultAssertionException` message when the assertion fails, replacing the default `ToString()`
rendering; it is validated as non-`null` up front and never invoked on success. The parameterless
overloads keep their current message rendering.

**S4 - Verification.** Tests cover every new method through public behavior: success returns the
awaited payload, failure throws `ResultAssertionException` naming the error, the typed tier returns
the exact typed error, a `null` `Task` receiver throws `ArgumentNullException`, a faulted task's
exception and a cancellation propagate unchanged, `default(ValueTask<Result>)` fails carrying
`Error.None`, and the describer overrides the typed failure message, runs at most once and is not
invoked on success. The `ResulTus.Testing` module stays at or above the 90% coverage gate; Release
build, full solution tests, ApiCompat snapshot, SnippetGate and DocFX stay green.

**S5 - Documentation.** `src/ResulTus.Testing/README.md` documents the async helpers and the
describer with a compiled snippet; `docs/testing.md` gains an async-assertions section;
`src/ResulTus.Testing/CHANGELOG.md` and the root `CHANGELOG.md` record the additive change under
`[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | pending | |
| T2 | S4 | inline | pending | |
| T3 | S4, S5 | inline | pending | |

## Log

**L1 - Owner request (2026-12-22).** "Vamos en orden" — follow the proposal's delivery order; the
next item after `Validation.FluentValidation` `ValidateAll` is `ResulTus.Testing`
`ShouldSucceedAsync`/`ShouldFailAsync` for `ValueTask<Result<...>>` and `Task<Result<...>>`, plus an
optional describer for `TError`, so Arquitectura tests assert `ValueTask` handlers directly.
