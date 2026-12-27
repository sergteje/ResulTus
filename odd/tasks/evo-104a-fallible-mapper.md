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
| T1: Analyze existing generator and document contract | S1,S2,S3 | Mapper extraction | Done | — |
| T2: Implement opt-in mapping and diagnostics | S1,S3 | generator | Implemented bounded creation shapes; CI pending | — |
| T3: Public-interface regressions, packed consumer, AOT and CI | S1,S2 | tests | Expanded; CI pending | — |
| T4: Evaluate scenario in Arquitectura after release | S2 | consumer | Pending | — |

## Log

- L1: “Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura”.
- L2: Issue #284 requires both Result<T> and Result<T,TError> converter flavors. Existing object conversion emits an expression including the destination constructor and assignments. A fallible path needs a statement plan so each conversion runs once, failure returns before construction and direct mappings remain unchanged.
- L3: Proposed instance partial signatures are Result<TTarget> Map(TSource source) and Result<TTarget,TError> Map(TSource source), with [MapConverter] returning the matching Result tier. This is a proposed design, not implemented or validated. Source member evaluation order, null handling, diagnostics, inheritance and nested mapping require explicit tests before implementation can be accepted.
- L4: The local environment lacks a .NET SDK; Release tests, packed consumers and AOT must run in GitHub CI. No public compatibility or performance claim is made.

- L5: Add an explicit opt-in marker [MapFallible] in the proposed consumer surface. Existing mapper methods returning Result-shaped values must retain their current semantics unless marked. API name and shape are candidate design pending implementation and compatibility review.
- L6: Added initial public-consumer regression tests for shared and typed errors, first-failure short circuit, one call per conversion, and constructing the destination only after success. These tests are expected to fail until the proposed marker and generator implementation exist. Additional tests remain necessary for null, constructor parameters, exceptions, cancellation, ambiguity, and unchanged legacy behavior. CI and Arquitectura validation are pending.

- L7: Implemented an initial opt-in plan for direct readable members and parameterless destination construction. It executes each member conversion before construction and returns the first matching-tier Result failure. Configured and unsupported object shapes emit diagnostics. Added tests for shared/typed errors, successful values, exception and cancellation propagation, nullable converter arguments, null source, ambiguity and legacy paths. This subset does not complete issue #284: constructor arguments, configured/flattened paths, richer null policies and complete compatibility still require implementation and tests. Current CI and generated API snapshot remain pending; no merge or release authorization inferred.

- L8: Initial branch CI 52164181289 passed after replacing direct Error.Validation in the packed consumer with a generated error factory. Extended the straight-line plan to by-value constructors, non-nullable flattened/configured paths, explicit exclusions and strict root source coverage; typed direct conversions now complete before construction. Reject nullable intermediate paths and conditional/update shapes with explicit diagnostics rather than invent missing-path semantics. Tests and packed constructor example added; full new-head CI and Arquitectura are still pending. No new dependency or API marker beyond the original proposal.
