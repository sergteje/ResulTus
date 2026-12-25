# Diagnostics audit — reserved error tags

Objective: a successful measured activity never carries stale reserved error tags.
Branch: `fix/diagnostics-reserved-error-tags-179`. Delivery: one PR, no version/tag change.
Test runner: `dotnet test tests/ResulTus.Diagnostics.Tests/ResulTus.Diagnostics.Tests.csproj -c Release`.

## Specs

- **S1** — #179: "Clear or assign canonical reserved error tags on success, preserve unrelated custom tags and proper failure tags; verify Activity results with custom conflicting tags without affecting metrics cardinality."

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | inline | passed locally; full CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

### L2 — baseline reproduction

A focused net11.0 Release test on the audit commit failed because the success activity
retained both custom reserved error tags; the failure test remained green. Clear those
two keys only on a successful outcome, after recording its outcome tag. The no-listener
path and failure, metrics, and event paths remain unchanged.

### L3 — verification

Release, SDK 11.0.100: 61/61 tests passed on each of net8.0, net9.0, net10.0 and
net11.0. The activity regressions use conflicting reserved keys on success and failure,
including task-based measurement; all unrelated existing event/metric tests remain green.
Full CI pending; no numeric benchmarks or publication were performed.
