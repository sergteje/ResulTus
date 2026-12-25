# Audit R02, R03 and R09 — generated contract boundaries

**Objective.** Reject unordered numeric values, preserve inherited validation, and honor cancellation
in generated asynchronous validators (#167, #168, #174).
**Branch.** `fix/contracts-audit-boundaries`
**Delivery.** One PR for the related generator changes; release version and merge remain with the owner.
**Test runner.** `dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release`,
plus SnippetGate, SkillGate and full Release CI. No benchmark execution.

## Specs

**S1 — Owner request (2026-12-25).** "Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura"

- #167: reject NaN with inclusive numeric bounds and preserve nullable skips.
- #168: validate inherited accessible property slots; overrides select the nearest declaration of
  each validation attribute kind, including all repeatable attributes of that kind on the same
  declaration. A hidden validated base slot is diagnosed, not dropped. Resolve inherited
  comparisons in the attribute's declaring type; diagnose inaccessible rule-bearing properties.
  Async/DI analysis must agree with the extracted properties.
- #174: check cancellation at async validator entry, around rules and nested validation, and
  before returning. Do not convert cancellation into an invalid result or evaluate subsequent
  rules after cancellation.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | #167 inclusive range condition and regression | locally verified | This PR |
| T2 | S1 | #168 shared inheritance/override traversal, DI and comparison regressions | locally verified | This PR |
| T3 | S1 | #174 cancellation checks and non-cooperative regressions | locally verified | This PR |
| T4 | S1 | Document generator behavior and Unreleased changelog | implemented | This PR |

## Log

**L1 — Owner request.** "Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura"

**L2 — Baseline.** SDK 11.0.100 Release focused generated tests: four failed and one passed on net11.
NaN produced no failure; inherited comparison to a base property generated RESULTCONTRACT004;
pre-canceled and last-rule-canceled validators both returned `ok:1`. Original code then patched
without changing public runtime interfaces.

**L3 — Verification.** Focused Contracts test suite passes 115/115 on each net8, net9, net10 and
net11 (460 executions), including 16 new regression executions per framework. Rules are
reflection-free and generated async/DI shape is preserved for inherited rules; an emitted reference
assembly also validates inherited and nested async contracts. SkillGate validates all 25 skills.
No version/tag, benchmark or source-control action outside the authorized feature branch.
Full Release CI remains the integration gate.
