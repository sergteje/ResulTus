# Observability message redaction

**Objective.** Resolve #119 by offering independent opt-in result message suppression for Logging
and activity status descriptions for Diagnostics.
**Branch.** `feat/observability-message-redaction`
**Delivery.** Additive public API in two existing packages, no new dependencies; release preparation
follows the package-specific versioning policy. The preceding #114 metrics fix is independent.
**Test runner.** Release tests for Diagnostics, Logging, AspNetCore and ApiCompat, plus
`dotnet test ResulTus.slnx -c Release` through CI.

## Specs

**S1** (issue #119) — "With suppression enabled, the sentinel is absent from both rendered and
structured library-owned fields and from span descriptions."

**S2** (issue #119) — "Explicit diagnostics and legacy defaults are covered. Verify that safe codes,
trace correlation and bounded metrics behave as documented."

**S3** (issue #119) — "Test sync/async, typed and ordinary failures, cancellation, thrown exceptions,
no listeners and policy isolation. Avoid changing operation outcomes."

**S4** (issue #119) — "Document a production configuration and the limits of #89. Review additive
API changes, snapshots and both module changelogs. Run Logging and AspNetCore tests alongside
Diagnostics."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | this commit |
| T2 | S3 | inline | done | this commit |
| T3 | S4 | inline | done | this commit |

## Log

**L1 — Owner request (2026-12-25).** "Sigue con el resto de issues y pr que están en el chat de ResulTus"

**L2 — Implementation decision.** A scoped `ILogger.WithoutResultErrorMessages()` decorator
covers every existing logging overload without changing signatures. It forwards unrelated logs
and scopes. It projects the internal result state before sending to the sink; the original result
and logger remain untouched. `ResultDiagnosticsOptions.SuppressErrorMessages` is passed to the
shared recording helpers from all options overloads, and only the activity status description is
omitted. Both options retain codes, including exception type names, and caller-defined fields.

**L3 — Verification.** Focused regression tests cover result/telemetry semantics, original policies,
exception and cancellation propagation, and isolation between pending asynchronous calls.
Local Release net11.0: RED before the new property (CS0117); GREEN Diagnostics 60/60,
Logging 65/65 and AspNetCore 112/112. The full Release CI verifies all supported TFMs,
AOT/consumer workloads, snapshots and snippets.
