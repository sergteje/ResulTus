# EVO-702a — Safe Map code fix

Objective: offer a conservative Roslyn code fix for RESULT004 (issue #291).
Branch: feat/evo-702a-safe-map-codefix. Delivery: draft feature PR; runner: Release CI and packed compiler matrix.

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add IDE code fix with semantic safety checks and trivia preservation | S1,S3,S4 | analyzer code-fix component | Planned | — |
| T2: Test equivalent calls, unsafe shapes, effects, and Fix All | S1,S4 | Roslyn workspace tests | Planned | — |
| T3: Ship separate IDE assembly in the existing analyzer package and verify compiler selection | S1,S3,S4 | packaging and compiler matrix | Planned | — |
| T4: Document limits and verify applicable Arquitectura usage after release | S2,S4 | docs and consumer | Planned | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: RESULT004 covers the existing shared-error Result<T> Bind diagnostic, including false-positive/non-value forms where Map is not valid. The code fix does not change diagnostic coverage. Only the canonical ResultExtensions.Bind<T,TOut> + Result<TOut>.Success(value) with a single identity-typed factory argument and simple lambda expression or single return block is eligible. Preserve explicit generic arguments, skip named Bind arguments, directives and explicit lambda return types, and speculatively rebind the rewritten Map invocation to the canonical extension and original constructed type/parameter types. Unsafe or unresolved calls receive no action. The receiver/value expressions are not duplicated; original trivia is not discarded.
- L3: Workspaces/MEF dependencies belong to a separate non-packable IDE component under the analyzer source tree for the same existing package. No runtime package graph change or new NuGet ID. The compiler-only analyzer assembly stays independent of Workspaces; both payloads use the existing versioned Roslyn 5.12 asset path and the packed compiler selection gate verifies both. Local SDK unavailable; CI is required.
