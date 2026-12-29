# Wave 4 Q06 — dependency-sensitive public consumer compatibility (#331)

**Objective.** Extend the existing immutable mixed/public release verification to execute
actual public runtime behavior for dependency-sensitive package combinations, and retain
existing public API and graph compatibility gates.
**Branch.** `quality/wave4-331-compat`
**Delivery.** Tooling-only changes in ReleaseVerification and PackedConsumers; no runtime
or publication changes, new package versions, baselines, or external Arquitectura work.
**Test runner.** `dotnet run --project scripts/ReleaseVerification -c Release -- self-test`;
CI's existing packed-consumer matrix, API compatibility, and the release batch
`batch-check-consumers` / public `verify` commands.

## Specs

**S1 — Owner and inventory.** "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno".
Base 25b8d7d already includes API snapshots with removal fixtures, SDK PackageValidation,
an SDK 11 combined candidate matrix (net8–11, multiple generators), independent
net8 isolated consumers, exact package bytes/manifest/graph guards, AOT and stock-compiler
compatibility. Issue #313 and PRs #314/#315 established the missing direct core dependency in
Contracts 1.3.0: actual public Validation 1.9.0 permitted core 1.8.0, while Contracts
had compiled against core 1.9.0. The source-only candidate matrix masked the broken lower
bound; exported-type enumeration was insufficient. Fixes 1.3.1 and Contracts.Mediator
1.2.1 remain immutable. The existing preflight checks the actual selected-candidate overlay
plus the public graph before credentials; public verification uses NuGet.org only.

**S2 — Real behavior, exact package graph.** Reuse the isolated candidate source for
Contracts' nested typed context validation, the FluentValidation adapter's native selection,
ordered typed async issues, original-instance success and cancellation, and a new direct
Contracts.Mediator ordered composite typed-result validation/pipeline probe. Verify actual
handler short-circuit/success and caller cancellation. Use only the exact primary package
reference in the mixed/public probes, so no additional dependency reference masks its nuspec
minimum. Keep the candidate-only generated Mediator test with its existing generator
companion and all other generator cases unchanged. No repository project reference.

**S3 — Matrix.** SDK 11/net8.0: isolated exact all-candidate probes; SDK 11/net8–11: existing
combined candidate consumers, including multiple generators; SDK 11/net11.0: mixed
selected-candidate/public before credentials and public-only verification after exact archive
proof. For mixed/public, use the dependency minimum declared by the actual restored primary
and the transitive graph, not the current source checkout's version. The corrected published
Contracts.Mediator 1.2.1 requires Contracts 1.3.1; base source has Contracts 1.3.2 and core
1.9.0. Do not claim compatibility with Contracts 1.3.0 or any artificially downgraded
dependency. FluentValidation adapter 1.10.1 has its authoritative package dependency floors
in its nuspec. No attempt to test arbitrary unsupported combinations.

**S4 — Negative controls and security.** Preserve ApiCompat's existing
`GenericOverloads_ShouldRemainDistinct` removal fixture and the packed manifest guard's
deliberately lowered internal/external floor, wrong bytes and missing graph edge fixtures.
Add precise release graph rejection for a wrong resolved version, wrong package cache
and a non-package library. Self-test checks exact shared probe copies in both mixed and
public-only modes without a generator pin or project reference. No credentials, uploads,
automatic baseline writes or release workflow changes; build, run and graph failures
continue to block the existing preflight before authorization.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | subagent inventory | done | this change |
| T2 | S2, S3 | subagent | done | this change |
| T3 | S4 | subagent | done | this change |
| T4 | S2, S3, S4 | CI | pending | — |

## Log

**L1 — Owner request (2026-12-29).** "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno".

**L2 — Decision and evidence.** The previous #313 ODD record documents the actual broken and
corrected public graphs and verified pre-credential batch. This change reuses
`Consumer.RunAsync` without any publication access; the new targeted probe sources are
shared with the ordinary isolated CI gate rather than duplicating behavior or introducing
a second publisher. Existing API compatibility and manifest/floor negative controls remain
authoritative.

**L3 — Local verification.** ReleaseVerification built on SDK 11 in Release with 0 warnings
and 0 errors; its complete offline self-test passed, including prepared shared behavior
sources and specific negative graph diagnostics. Actual candidate/public integration
execution requires the package feeds and CI artifacts; no new publication was attempted.

**L4 — Mixed/public verification follow-up.** The previous CI tested all-candidate
fixtures and graph self-tests, but did not run the live mixed/public preflight. The new
read-only proof builds one package at a time from the checked-out source, compares its
per-framework dependency declarations before and after assigning an unpublished temporary
prerelease identity, and uses the existing batch consumer gate with a single-archive
overlay and NuGet.org for all other packages. Its fresh restore cache, exact candidate
byte proof and package-only library check remain in force. ReleaseVerification logs the
actual resolved package IDs/versions. Each of the three dependency-sensitive integrations
is checked separately, as are existing negative graph fixtures. CI evidence pending.
