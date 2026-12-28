# EVO-605b — Nested generated unions

Objective: support accessible nested [Union] partial class/record declarations with preserving container identity, generic parameters, constraints and accessibility (#292).
Branch: feat/evo-605b-nested-unions. Delivery: draft feature PR; Runner: Release CI (local SDK unavailable).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Model and emit nested partial containers; preserve top-level behavior | S1,S3,S4 | generator | Implemented; prior full CI passed; renewed CI pending | — |
| T2: Validate type shape, constraints, accessibility, hint identity and incremental changes | S1,S4 | generator tests, packed consumer, AOT | Implemented; prior full CI passed; renewed CI pending | — |
| T3: Document limits and verify Release CI | S1,S4 | docs and CI | Docs updated; prior full CI passed; renewed CI pending | — |
| T4: Verify applicable Arquitectura scenario post-publication | S2 | consumer | Pending post-publication | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #292 extends the supported top-level declarations. Partial, non-file-local class/record and non-ref-like struct containers are supported at arbitrary depth; static/abstract/sealed/readonly modifiers and generic constraints retained. Interface/ref-like/nonpartial containers, ref-like type parameters, shadowing type parameters and collisions with generated members are rejected with RESULTUNION002. Union target restrictions and existing top-level hints are unchanged. Nested hints use separate path segments for namespace, containing type names/arity and union name/arity to avoid namespace-versus-type collisions. Preserve default variant rules and permit internal variants only when the effective union domain is assembly-limited. No reflection or dependencies.

- L3: Implemented nested declaration and constraint extraction, qualified names, independent metadata hint paths and wrapper emission. Existing top-level hint and emission retained. Added regression tests for generic/record/readonly/static containers, escaped names, private/internal variants, equality and exhaustive Match, collisions, repeat generation on reused driver, unsupported and shadowing shapes; packed consumer and AOT sample now exercise nested generic declarations. No local SDK; Release CI and Arquitectura remain pending.

- L4: Previous branch CI [52165669345](https://github.com/sergteje/ResulTus/actions/runs/52165669345) passed all 12 jobs including packed/compiler consumers, Windows/Linux AOT and Docs; dependency review [52165669336](https://github.com/sergteje/ResulTus/actions/runs/52165669336) passed. All 18 official checks passed including CodeQL and GitGuardian. Union tests 156/156 passed on each .NET 8, 9, 10 and 11. Forward synchronization with current main preserves the nested-union generator implementation and all prior dependencies and AOT examples; renewed combined CI required. Actual Arquitectura consumer verification remains post-release. No local SDK or absolute performance claim.
