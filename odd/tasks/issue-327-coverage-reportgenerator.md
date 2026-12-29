# Q02 — ReportGenerator coverage presentation (#327)

Objective: publish navigable coverage reports derived from the exact per-module Coverlet inputs that decide the existing line-coverage gate. Branch: chore/wave4-327-reportgenerator. Delivery: independent tooling PR with pin, script fixtures, CI artifact and documentation; no package publication. Test runner: PowerShell fixtures, actual pinned .NET tool smoke and Release CI.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — "ReportGenerator Informes HTML de cobertura Incorporar"

Issue #327 requires a pinned local tool, matching per-module provenance, a summary and a report retained after gate failure, explicit errors for stale/invalid input and no runtime dependency. The existing per-package >=90% unique line gate and net10.0 inputs remain authoritative.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify local tool/version and existing gate contract | S1,S2 | research | done | pending parent commit |
| T2: Export gate-scoped unique line data and provenance, generate HTML and machine summary | S1,S2 | scripts | done | pending parent commit |
| T3: Test success, threshold failure, invalid/stale/missing input and mapping; wire CI artifact | S1,S2 | fixtures/CI | locally verified; CI pending | pending parent commit |
| T4: Document reporting scope, command, artifact and limitations | S1,S2 | docs | done | pending parent commit |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — baseline 25b8d7d and issue #327; preserve the existing collector invocation, module list, threshold comparison, input provenance, and test/coverage separation. Expose the exact deduplicated location map for presentation, normalize report filenames to repository-relative tracked source paths (unknown paths become opaque), and never merge transitive package nodes or multiple TFMs.
- L3 — NuGet official flat container lists 5.6.5; inspected its actual package: Apache-2.0, DotnetTool with net8.0–net11.0 entrypoints, including net11.0. Upstream usage: https://reportgenerator.io/usage and https://github.com/danielpalme/ReportGenerator. Pin 5.6.5 in the existing local tool manifest.

- L4 — Share the exact 19-module coverage inventory between gate and renderer. The existing Coverlet calculator retains authority; the presentation exports its unique file/line/hit map, uses repository-relative tracked paths or stable opaque hashes, and includes the gate outcome and SHA-256 provenance. The renderer rejects stale, missing, altered or inconsistent input, verifies the final ReportGenerator counts, and renders available modules even after a threshold or input failure.
- L5 — Locally restored pinned ReportGenerator 5.6.5 with SDK 11.0.101. Existing `coverage-report-tests.ps1` passed. Actual `coverage-report-presentation-tests.ps1` passed: real coverage gate exited 1 for Core 2/3 (66.67%), 18 other modules passed; ReportGenerator emitted HTML and its JSON summary counted exactly 20/21 across all modules. Tests additionally prove source-path privacy, exclusion of transitive inputs, duplicate folding, rejection of stale/missing/tampered inputs and missing package inventory, and partial HTML after broken module evidence. Workflow action pins and `git diff --check` passed. Full Release CI remains pending.
- L6 — Seven-day CI artifact on gate success or failure; raw Coverlet XML remains runner-local to avoid disclosing paths; logs plus the manifest and sanitized exact-input projection retain failure evidence. Explicitly no runtime dependencies or package/version publication.

- L7 — Actions CI 52480160344 failed the existing literal DocfxSiteConfigTests coverage invocation assertion on all four TFMs. Restored `pwsh -File scripts/coverage-gate.ps1` syntax, retaining the new presentation argument and unchanged gate threshold. Retry required.
