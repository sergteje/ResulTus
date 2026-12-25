# Exceptional workflow compensation

Objective: allow consumers to opt into best-effort compensation when forward execution throws or is canceled.
Branch: `feat/exceptional-compensation-90`. Delivery: additive, no dependencies, no merge or release.
Test runner: `dotnet test tests/ResulTus.Workflow.Tests/ResulTus.Workflow.Tests.csproj -c Release`, full Release CI.

## Specs

Owner request: "Cuando vas a atacar la 87,89,90,91 y 96?" — issue #90.

- **S1** — Preserve default behavior, normal returned failures and recovery. Configuration is immutable when built.
- **S2** — On opted-in forward exceptions and cancellation, unwind only completed compensated steps, reverse order with the last successful state (including nested branches). Rethrow the original exception, never a Result failure.
- **S3** — Use an independent positive finite cooperative cleanup deadline. Continue after returned/errors or thrown compensation exceptions while the deadline permits; report failures and skipped remainder. Observer exceptions cannot replace the original; no duplicate unwind on ordinary recovery/compensation exceptions.
- **S4** — Verify cancellation, exceptions, branch state, compensation failures, deadline with a deterministic clock, snapshot, normal failures, validation and compatibility; update API snapshot, docs and skill.

- **S5** — Prepare the next package minor version for this additive API change, as requested: "Pues arregla ambas. Además de lo que se ha subido a main creo que hay que subir de versión a los paquetes nuget lo mismo con estas 2". Keep the validation baseline unchanged; prepare metadata only, without tagging or publishing.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S3 | inline | implemented | this commit |
| T2 | S4 | inline | tests and docs authored; CI pending | 582ea91 |
| T3 | S4 | inline | pass the xUnit cancellation token to ordinary test executions; CI pending | bc93dba |
| T4 | S5 | inline | prepare package version 0.3.0; CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Cuando vas a atacar la 87,89,90,91 y 96?

### L2 — design

Existing workflow S3 deliberately propagates exceptions and cancellation unchanged. The new path catches only exceptional forward execution and observes final-step cancellation when opted in, leaving returned failures, recovery, and ordinary rollback alone. A per-execution checkpoint, allocated only on opt-in, tracks nested states. The cleanup token is independent and time-provider-backed; synchronous or non-cooperative compensation cannot be forcibly interrupted. The optional failure observer never supersedes a primary exception. No persistent or atomic execution is claimed.

### L3 — verification

Reviewed the current contracts, branch implementation, deterministic test clock, and API snapshot renderer. Reused the existing test-only clock by source link, not a runtime dependency. Local .NET SDK unavailable; all authored tests and the snapshot require GitHub Actions validation. No release attempted.

### L4 — review and verification correction

> Pues arregla ambas. Además de lo que se ha subido a main creo que hay que subir de versión a los paquetes nuget lo mismo con estas 2

The build-and-test job of run 51701348022 failed on xUnit1051 at six ordinary `ExecuteAsync` invocations, for net8.0 through net11.0. Pass `TestContext.Current.CancellationToken` at those sites; retain the explicit caller token in the two tests that assert its identity and independent cleanup. No production behavior or public API changes. The next CI run must verify the Release build, tests, coverage, and gates. Versioning is tracked separately.

### L5 — version preparation

The new opt-in public API is additive, so Workflow advances from 0.2.0 to 0.3.0 under the independent package versioning strategy. Move its Unreleased feature entry into the 0.3.0 section; leave the validation baseline unchanged until a published version exists. No tag or publication is made.
