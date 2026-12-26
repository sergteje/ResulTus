# EVO-605a — Top-level generic generated unions

Objective: add top-level generic [Union] declarations preserving generated behavior.
Branch: feat/evo-605a-generic-unions
Delivery: #268 via stacked PR on #262 (which includes #252); integrate after both dependencies.
Test runner: dotnet test ResulTus.slnx -c Release; exact CI, packed and Native AOT consumers.

## Specs

- S1 — Owner: “Venga con las de ResulTus”. Deliver approved evolutionary backlog.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. Keep generator provider-independent; no new dependencies.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | Generic model, emitted declaration, type constraints, metadata arity and Match collision-safe type parameter | Implemented; exact CI pending | — |
| T2 | S1,S2 | Compiler tests, exception diagnostics, distinct closed instantiations, packed and AOT consumer and package docs/skill/changelog | Implemented; exact CI pending | — |

## Log

- L1: “Venga con las de ResulTus”.
- L2: Issue #268 and EVOLUTION.md define generic top-level containers only. Existing nongeneric emitted output and diagnostic IDs remain unchanged; RESULTUNION002 wording updated to describe supported scope.
- L3: #252 changes AOT smoke Program.cs, #262 modifies runtime operators; no generator overlap. Branch stacked on #252; retarget after dependency integrations. No merge or release during recovery freeze.
- L4: Generic semantic type/constraint extraction and escaped identifiers, metadata arity hint name, separate declaration/constructor forms, deterministic Match result type name. Type parameters colliding with fixed generated member/identifier names and ref-like type parameters remain unsupported.
- L5: Compiler fixtures for class/record, constraints, nullable, escaped identifiers, arities/namespaces, negative exhaustive Match, rejected independent generic and ref-like variants; packed and AOT smoke exercise closed generic dispatch. Existing nongeneric regression tests unchanged except obsolete rejection of all generic containers. Harness currently tests deterministic output; no tracked incremental-step infrastructure available. Local dotnet unavailable; exact CI required.
- L6: Exact #262 integration head 826436c includes #252 and both runtime Union features. Synchronized via two-parent merge, auto-merged guide without conflicts and retargeted the PR to #262 to keep the generator-only diff. Exact combined CI pending.
