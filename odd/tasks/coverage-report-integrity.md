# Coverage provenance and unique source-line gate — RT-022 / RT-023

**Objective.** Resolve #115 and #116 without altering the owner's 90% per-module gate.
**Branch.** ci/coverage-report-integrity.
**Delivery strategy.** One PR for the related provenance and calculation changes.
**Test runner.** PowerShell deterministic fixtures and the existing Release CI coverage step.

## Specs

**S1** — Owner request: "Sigue con el resto de issues y pr que están en el chat de ResulTus".
For #115, bind each module's coverage gate to one (and only one) report from a fresh invocation-local
directory, preserving diagnostics and the existing allocation-test exclusion.
**S2** — Same request, #116: count each executable module source location once, retain the maximum
hit, gate the raw ratio, and compare to the former algorithm on those same reports.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | inline | implemented, awaiting CI | this commit |
| T2 | S2 | inline | implemented, awaiting CI | this commit |
| T3 | S1, S2 | inline | local fixtures PASS, awaiting CI | this commit |

## Log

**L1 — Owner request (verbatim).** "Sigue con el resto de issues y pr que están en el chat de ResulTus"

**L2 — Decision.** Use explicit results directories, require exactly one report and preserve failing
reports plus test output. Scope by the Coverlet module package identity, prefer class summaries
(method lines only if the class summary is empty), normalize separators and dot path segments,
and combine duplicate locations by any hit. Compare with the historic regex calculation for evidence
only; retain the raw-ratio threshold. The two Validation module checks keep independent executions
against their shared test project.

**L3 — Evidence.** PowerShell 7.4.6 `-File scripts/coverage-report-tests.ps1`: PASS, including
same-timestamp simultaneous runs, the 1/2 vs 2/3 reproduction and exact-threshold boundaries.
