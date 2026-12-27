# Fallible generated mapping (EVO-104a)

Objective: generate creation mappings that preserve the first Result converter failure.
Branch: feat/evo-104a-fallible-mapper. Delivery: draft PR for issue #284. Test runner: Release CI.

## Specs

- S1 — Owner: “Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando”.
- S2 — Owner: “Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura”.
- S3 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Analyze existing generator and document contract | S1,S2,S3 | Mapper extraction | In progress | — |
| T2: Implement opt-in mapping and diagnostics | S1,S3 | generator | Pending | — |
| T3: Public-interface regressions, packed consumer, AOT and CI | S1,S2 | tests | Pending | — |
| T4: Evaluate scenario in Arquitectura after release | S2 | consumer | Pending | — |

## Log

- L1: “Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura”.
- L2: Issue #284 requires both Result<T> and Result<T,TError> converter flavors. Existing object conversion emits an expression including the destination constructor and assignments. A fallible path needs a statement plan so each conversion runs once, failure returns before construction and direct mappings remain unchanged.
- L3: Proposed instance partial signatures are Result<TTarget> Map(TSource source) and Result<TTarget,TError> Map(TSource source), with [MapConverter] returning the matching Result tier. This is a proposed design, not implemented or validated. Source member evaluation order, null handling, diagnostics, inheritance and nested mapping require explicit tests before implementation can be accepted.
- L4: The local environment lacks a .NET SDK; Release tests, packed consumers and AOT must run in GitHub CI. No public compatibility or performance claim is made.

- L5: Add an explicit opt-in marker [MapFallible] in the proposed consumer surface. Existing mapper methods returning Result-shaped values must retain their current semantics unless marked. API name and shape are candidate design pending implementation and compatibility review.
- L6: Added initial public-consumer regression tests for shared and typed errors, first-failure short circuit, one call per conversion, and constructing the destination only after success. These tests are expected to fail until the proposed marker and generator implementation exist. Additional tests remain necessary for null, constructor parameters, exceptions, cancellation, ambiguity, and unchanged legacy behavior. CI and Arquitectura validation are pending.
