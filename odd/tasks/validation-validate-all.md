# ResulTus.Validation.FluentValidation ValidateAll

**Objective.** Add multi-validator aggregation to `ResulTus.Validation.FluentValidation` so a
Mediator `ValidationBehavior` (or any caller with several `IValidator<T>` instances) can validate
once with the package instead of looping over validators and assembling `ValidationIssue`s by hand.
The new methods run every validator, preserve issue order, messages and codes, and offer
synchronous, `Task` and `ValueTask` entry points.
**Branch.** `feat/fluentvalidation-validate-all`
**Delivery.** Additive API on the existing `ResulTus.Validation.FluentValidation` package
(independent SemVer; release preparation keeps `<Version>`/baseline handling for the owner). No new
dependency, no new package; push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Validation.Tests/ResulTus.Validation.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Validation.FluentValidation` keeps targeting
`net8.0;net9.0;net10.0;net11.0` with trimming/AOT enabled and the same `ResulTus`,
`ResulTus.Validation` and `FluentValidation` references. The existing `Validate<T>` and
`ValidateAsync<T>` extensions keep their signatures and behavior. The new surface is additive and
XML-documented.

**S2 - Synchronous aggregation.** `FluentValidationExtensions` exposes
`ValidateAll<T>(this T instance, IEnumerable<IValidator<T>> validators)` returning
`Result<T, ValidationErrors>`. It runs **every** validator in enumeration order (no short-circuit)
and collects all failures in each validator's reported order, preserving each failure's property
name (empty when missing), message, code and duplicates. It returns a success carrying the same
`instance` when no validator fails, including an empty `validators` sequence. A `null` `instance`
or `null` `validators` throws `ArgumentNullException` naming the argument; a `null` element inside
`validators` throws `ArgumentException` naming `validators`. FluentValidation exceptions, including
`AsyncValidatorInvokedSynchronouslyException` for asynchronous rules, propagate unchanged.

**S3 - Task aggregation.** `FluentValidationExtensions` exposes
`ValidateAllAsync<T>(this T instance, IEnumerable<IValidator<T>> validators, CancellationToken
cancellationToken = default)` returning `Task<Result<T, ValidationErrors>>`. It awaits each
validator's `ValidateAsync(instance, cancellationToken)` sequentially in enumeration order,
forwarding the token to every validator, and applies the same aggregation, success, validation and
exception rules as S2. Cancellation surfaces as `OperationCanceledException` instead of a
validation failure.

**S4 - ValueTask aggregation.** `FluentValidationExtensions` exposes
`ValidateAllValueTaskAsync<T>(this T instance, IEnumerable<IValidator<T>> validators,
CancellationToken cancellationToken = default)` returning `ValueTask<Result<T, ValidationErrors>>`
with the same sequential, token-forwarding, aggregation, success, validation and exception
behavior as S3. Existing `Validate`/`ValidateAsync` signatures are not changed.

**S5 - Verification.** Tests cover every new method through public behavior: all validators run
even when an earlier one fails, combined issues equal the concatenation of each validator's own
issues in validator order (fields, messages, codes, duplicates preserved), valid input returns a
success carrying the same instance, empty validators succeed, `null` instance/validators throw
`ArgumentNullException`, a `null` element throws `ArgumentException` naming `validators`, the
`CancellationToken` reaches asynchronous validators, an already-cancelled token throws
`OperationCanceledException`, and the synchronous path throws
`AsyncValidatorInvokedSynchronouslyException` for async rules. The `ResulTus.Validation.FluentValidation`
module stays at or above the 90% coverage gate; Release build, full solution tests, ApiCompat
snapshot, SnippetGate and DocFX stay green.

**S6 - Documentation.** `src/ResulTus.Validation.FluentValidation/README.md` documents the three
aggregation methods with a compiled snippet; `docs/error-handling.md` mentions the aggregation
methods in its FluentValidation section; `src/ResulTus.Validation.FluentValidation/CHANGELOG.md`
and the root `CHANGELOG.md` record the additive change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4 | inline | done | 2fd50ee |
| T2 | S5 | inline | done | 2fd50ee |
| T3 | S5, S6 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "El que prefiera dale" — choose the next Arquitectura adoption
package; picked `ResulTus.Validation.FluentValidation` `ValidateAll`/`ValidateAllAsync`/
`ValidateAllValueTaskAsync` so Arquitectura's `ValidationBehavior` can replace its manual
validator loop with the package while preserving all issues, order and codes.

**L2 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the new aggregation tests
were written first and failed RED as missing-API compile errors (CS1061/CS8130); the implementation
made the focused suite GREEN 42/42 on net8/9/10/11. Release build 0 warnings/0 errors; full
solution tests green (exit 0); ApiCompat snapshot regenerated with the 3 new
`ResulTus.Validation.FluentValidation` surface lines; `ResulTus.Validation.FluentValidation` module
coverage 100% lines (90/90, gate >=90%); SnippetGate 42 documents/227 blocks; DocFX 0 warnings/0
errors. `ValidateAllAsync` delegates to `ValidateAllValueTaskAsync` via `AsTask()`, so the async
loop exists once; the existing `Validate`/`ValidateAsync` methods keep their signatures and
behavior (their shared projection now uses the same `AppendIssues` helper).

**L3 - Release preparation (2026-12-22).** Owner approved publishing the new package.
`ResulTus.Validation.FluentValidation` moves to `<Version>1.8.0</Version>` with baseline `1.7.0`
and the package changelog section `[1.8.0] - 2026-12-22`; local `dotnet pack` produced the `1.8.0`
nupkg/snupkg; release tag `ResulTus.Validation.FluentValidation-v1.8.0`.
