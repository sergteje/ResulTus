# EVO-302b — Child validation context

Objective: propagate caller context and culture through fluent child and collection validation (issue #293).
Branch: feat/evo-302b-child-context. Delivery: draft feature PR. Runner: Release CI (no local SDK).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Forward data and culture with independent child condition cache | S1,S3 | internal implementation | Implemented; CI pending | — |
| T2: Cover nested objects, collections, missing context, cancellation, and independent executions | S1 | public tests, packaged consumer | Implemented; CI pending | — |
| T3: Release CI and applicable Arquitectura scenario | S2 | CI and consumer | Pending | — |

## Log

- L1: "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- L2: Issue #293. Parent rule sets continue selecting parent chains only; reached children run their default chains, as before. Context crosses fluent ChildRules, collection ChildRules and fluent SetValidator instance/factory. Existing generated and arbitrary interface validators have no context-aware contract and remain unchanged. No new public API or dependency. Child condition caches must be independent per child instance/element; forwarding a cache would incorrectly reuse condition results across elements. Cancellation remains control flow.

- L3: Implemented context/culture forwarding via child-local validation, preserving default child rule-set selection and independent condition caches. Added tests for inline object and collection paths, named selection, concrete validator factory/instance, concurrent async execution, missing/mismatched context and cancellation. Added isolated packed consumer and updated documentation. No API additions. CI and Arquitectura remain pending.
