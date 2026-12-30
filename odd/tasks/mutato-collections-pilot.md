# Adopt the experimental Mutato Collections pilot

Objective: retain a reproducible manual-only pilot for the exact approved benign scope.
Branch: `quality/mutato-collections-pilot`. Delivery: separate PR for #407; no publication.
Test runner: exact isolated Mutato 0.9.15 pilot, static syntax review and ordinary CI.

## Specs

- **S1** — "Entonces adoptamos mutato en ResulTus?"
- **S2** — "Pues venga un agente con mutato"

The reviewed decision is experimental opt-in/manual-only adoption; keep the existing
Stryker evidence and ordinary CI, and do not widen mutation scope. The prior
isolated one-file/two-test experiment is the reference.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S2 | manual workflow | candidate prepared | this commit |
| T2 | S1–S2 | isolated proof helper | candidate prepared; fresh proof pending review | this commit |
| T3 | S1–S2 | documentation | candidate prepared | this commit |
| T4 | S1–S2 | verification | ordinary CI and independently admitted exact proof pending | this commit |

## Log

### L1 — owner request (verbatim)

> Entonces adoptamos mutato en ResulTus?

> Pues venga un agente con mutato

### L2 — scope

Keep the old Stryker pilots and gates unchanged. Use manual dispatch on the
trusted default branch only, with no arbitrary inputs, no scheduled rollout and
no numeric ordinary-CI gate. Reuse the exact one-file/two-test isolated Mutato
0.9.15 proof, fresh dependency and license/advisory verification, offline
bounded non-root execution and complete validated structured evidence.
Source/test tree and build-input changes stop the experiment pending review.

### L3 — historical activation and current inputs

Historical run 52815063847 at frozen source 2db9a75d proved the isolated scope:
three directly attributed killed mutants, zero survivors, timeouts, compile errors
and uncovered mutants; two actual native/Mutato tests passed. The 100% score is
restricted to that one source file. The current reviewed source c199529f preserves
the exact source/test files and updates only the Collections public package-validation
baseline from 1.10.0 to 1.11.0; the new archive and actual restore graph still require
fresh proof. No source, package, regular CI, release or Stryker configuration changes
are included.
