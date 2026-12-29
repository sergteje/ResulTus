# Wave 4 Q03 — deterministic property-based testing (#328)

**Objective.** Extend the example-based regression suite with bounded, reproducible algebraic and
collection invariants, without changing production code.
**Branch.** `quality/wave4-cscheck`
**Delivery.** Test-only pilot in Core, Extensions, Union and Collections, private centrally pinned
dependency; no public API, package version, or Arquitectura change. Reviewable PR and existing CI gates.
**Test runner.** `dotnet test ResulTus.slnx -c Release`; focused property tests use the project and
filter documented below.

## Specs

**S1 — Test-only dependency.** The owner requested "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno".
Use CsCheck only in the four test projects. [CsCheck 4.9.1](https://www.nuget.org/packages/CsCheck/4.9.1)
is Apache-2.0, targets net8.0 and requires no package dependencies; it supports the repository's
net8/9/10/11 matrix. The 5.x line targets net10 or later, so do not adopt it in this pilot.

**S2 — Laws and domains.** Verify Map identity/composition and Bind left/right identity and associativity
on the value and typed result tiers for bounded integers, ordinary failure and supported default
failure states. Functions are pure, total and bounded (`+2`, `*3`, divisibility-based ordinary
failure); these laws do not claim equivalence for exception-throwing, side-effecting or non-total
callbacks. Nullable payloads/errors use a deterministic parity-based null/non-null partition; null
success is not default failure. Verify Option presence and Either/Union discriminants, including same-type
alternatives, and ensure the inactive branch is not invoked. No law is imposed on unspecified states.

**S3 — Collections and cancellation.** Use arrays of length 0–16 with values -2–2 to exercise empty
inputs, duplicates and mixed states, and compare actual order, first failure and traversal counts and
indexed outcomes against an independent model. Cancellation is a separate deterministic regression,
not an ordinary typed failure or a randomized timing race.

**S4 — Bounded replay.** CsCheck generates 256 cases per law by default from a single deterministic
PCG stream, independently per fact, without time-based budgets or random worker threads. A failing
case prints its exact pre-generation seed, case ordinal and input; this pilot guarantees exact
reproduction, not automatic shrinking. A deliberately false identity fixture must be detected and
replayed from a later iteration while the fixture itself succeeds by asserting the failure.

**S5 — Verification and packaging.** Release tests across all target frameworks and existing
AOT, package, consumer, coverage, snapshot and documentation gates must continue to pass. CsCheck
is absent from product dependency declarations and remains private to non-packable test projects.

## Run and replay

Normal CI uses a fixed seed `0N0XIzNsQ0O2` and 256 iterations per generated fact. To run one module:

```bash
dotnet test tests/ResulTus.Extensions.Tests/ResulTus.Extensions.Tests.csproj -c Release --filter FullyQualifiedName~PropertyTests
```

Reproduce a reported case by substituting its printed seed and the failing fact's fully qualified
name (example uses the default seed and Extensions):

```bash
RESULTUS_PROPERTY_SEED=0N0XIzNsQ0O2 RESULTUS_PROPERTY_ITERATIONS=1 dotnet test tests/ResulTus.Extensions.Tests/ResulTus.Extensions.Tests.csproj -c Release --filter FullyQualifiedName~PropertyTests.MapAndBind_RespectAlgebraicLaws
```

For an extended deterministic run, set `RESULTUS_PROPERTY_ITERATIONS=2000` and optionally choose
another valid CsCheck seed; the helper rejects iteration counts outside 1–10,000. The negative
fixture always runs its explicit seed and budget, independent of environment overrides. Existing
regression and allocation tests remain essential.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | subagent | done | this change |
| T2 | S2, S3 | subagent | done | this change |
| T3 | S4 | subagent | done | this change |
| T4 | S5 | CI | pending | — |

## Log

**L1 — Owner request (2026-12-29).** "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno".

**L2 — Implementation.** Issue #328 defines the pilot and its acceptance criteria. CsCheck's
`Sample` seed is first-iteration-only; the test helper deliberately uses its public generator
and PCG APIs to obtain a deterministic sequence and pre-generation replay seed for every case.
All dependency references are test-only with `PrivateAssets=all`.

**L3 — Local verification (2026-12-29).** The installed 4.9.1 package metadata confirms
Apache-2.0. Core net11 Release builds with 0 warnings and 0 errors; the direct xUnit in-process
runner passed 3/3 focused tests, including the negative replay fixture. The regular VSTest path
was blocked by local IPC restrictions; offline full-matrix build lacked apphosts for net8/9/10,
and complete offline restore lacked existing package baselines, Roslyn and NETStandard.Library.
Full Release matrix, package validation and remaining gates are for CI; do not treat the local
partial results as full acceptance.
