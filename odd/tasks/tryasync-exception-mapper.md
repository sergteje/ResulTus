# TryAsync exception mapper

**Objective.** Give `Result.TryAsync` and `Result.TryValueTaskAsync` the `Func<Exception, Error>`
overload the synchronous `Try` already has, so an asynchronous boundary classifies its own
exception while the exception is still in hand. Today a repository must write
`Result.TryAsync(...).MapError(error => ...)`, where the exception is already gone: every failure
collapses to one generic code and the exception identity (`SqlException.Number`, `Procedure`) is
lost.
**Branch.** `feat/tryasync-exception-mapper`
**Delivery.** One work unit: overloads + tests + API snapshot in one commit; documentation,
CHANGELOG and the version bump in the next. Push, PR and release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (Release is the CI configuration; the
allocation audits only hold there). Focused runs use `--filter "FullyQualifiedName~TryAsync"`.

## Specs

**S1 - Four overloads for parity.** `TryAsync<T>`, `TryAsync`, `TryValueTaskAsync<T>` and
`TryValueTaskAsync`, each with the shape
`(action, Func<Exception, Error> map, CancellationToken cancellationToken = default)`. The mapper is
the second parameter, mirroring the synchronous `Try(action, map)`.

**S2 - Mapping contract.** Any exception other than cancellation becomes
`Failure(map(exception))`, and the mapper receives the original exception instance, not a copy and
not `Error.FromException` of it. `ArgumentNullException.ThrowIfNull(map)`, so a null mapper fails
loudly and before the delegate runs.

**S3 - Cancellation is control flow.** Every `OperationCanceledException` (and derived type)
rethrows and the mapper is never invoked, exactly as in the overloads without a mapper and as the
durable rule in `AGENTS.md` states. Interpretation: the roadmap sentence "OperationCanceledException
with cancellationToken.IsCancellationRequested rethrows" is read as parity with the shipped
contract, not as "only when the token is cancelled", because an `OperationCanceledException`
thrown while the token is not cancelled is still cancellation. A test pins that reading.

**S4 - Token handling.** The token is checked before the delegate runs
(`ThrowIfCancellationRequested`) and the delegate receives it; an already-cancelled token means the
delegate never starts and the mapper never runs.

**S5 - Tests.** One test per rule the spec names: the mapper runs once on failure, never on success,
never on cancellation; the original exception reaches it; a null mapper throws
`ArgumentNullException`; each of the four overloads carries a mapped error. Written Given/When/Then
against the public interface.

**S6 - Surface is recorded.** XML documentation on every new member (build treats warnings as
errors), a CHANGELOG entry under `1.5.0`, and the regenerated snapshot in
`tests/ResulTus.ApiCompat.Tests/PublicApi/ResulTus.txt`. `EnablePackageValidation` compares against
the last released baseline, which stays at `1.3.0`: the bump to `1.4.0` belongs to the change that
follows the release, not to this one.

**S7 - Version.** `Directory.Build.props` moves from `1.4.0` to `1.5.0`; adding public API is a
minor bump per `odd/specs/versioning.md`. Tagging and publishing are the owner's step, not this
task's.

**S8 - Documentation.** `docs/error-handling.md` shows the mapper overload next to the existing
async capture section, and every new C# fence compiles under `scripts/SnippetGate`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S5 | inline | done | 19b4868 |
| T2 | S1, S2, S3, S4 | inline | done | 19b4868 |
| T3 | S6 | inline | done | 19b4868 |
| T4 | S7, S8 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-01, verbatim).** "adelante", in reply to the proposal "¿Arranco con
ResulTus 1.5.0 —overloads + tests + snapshot + docs— en `C:\Users\sergt\source\repos\sergteje\ResulTus`?".
The agreed order is ResulTus first, Arquitectura second: Arquitectura cannot compile against an
overload the package does not publish yet.

**L2 - Test-first evidence (2026-12-01).** `tests/ResulTus.Tests/TryAsyncMapperContractTests.cs` was
written first and failed to compile with `CS1501: Ninguna sobrecarga para el método 'TryAsync' toma 3
argumentos` on every call site, plus `CS1501` for `TryValueTaskAsync`. After the implementation:
`dotnet test tests/ResulTus.Tests -c Release -f net10.0 --filter "FullyQualifiedName~TryAsync"` reports
22/22, and the whole solution in Release reports 0 failures on `net8.0`, `net9.0`, `net10.0` and
`net11.0` (ResulTus.Tests 112/112 per framework, ApiCompat 11/11).

**L3 - Decision on S3 (2026-12-01).** The roadmap sentence mentions
`cancellationToken.IsCancellationRequested`; the shipped contract rethrows every
`OperationCanceledException` regardless of the token, and `AGENTS.md` states "Cancellation is control
flow, not an error". The overloads follow the shipped contract, and
`TryAsync_WithMapper_WhenTheDelegateThrowsCancellation_ShouldRethrowWithoutMapping` pins the reading
by throwing the exception while the token is not cancelled and asserting the mapper never ran.

**L4 - Surface and packaging evidence (2026-12-01).** `dotnet run --project scripts/ApiSnapshot --
--write` produced exactly four added lines in `PublicApi/ResulTus.txt`, one per overload.
`dotnet pack src/ResulTus` built `ResulTus.1.5.0.nupkg`/`.snupkg` with `EnablePackageValidation`
against baseline `1.3.0`, so the change is additive and the baseline stays untouched per
`odd/specs/versioning.md`. `scripts/SnippetGate` compiled 140 blocks from 24 documents, the new
`docs/error-handling.md` fence included. Fixed while there: `CHANGELOG.md` had no `[1.4.0]` link
reference and `[Unreleased]` still compared against `v1.3.0`; both now point at the released line.

**L5 - Next step (2026-12-01).** Owner decision: tag `v1.5.0` and let the release workflow publish,
then bump Arquitectura to `1.5.0` and replace the `.MapError(...)` fallback in the repository helpers
(ROADMAP item 1, Arquitectura half).
