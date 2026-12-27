# EVO-303b — Nested generated contracts

Objective: generate accessible [Contract] validators alongside nested declarations (issue #286).
Branch: feat/evo-303b-nested-contracts. Delivery: draft feature PR; runner: Release CI (net8–11, packed consumers and AOT).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Validate accessible nested shapes; reproduce partial containing type declarations and constraints | S1,S3,S4 | generator extraction | Implemented; CI pending | PR |
| T2: Scope validator collisions and deterministic hints by complete containing metadata identity; preserve top-level names and hints | S1,S4 | generator extraction | Implemented; CI pending | PR |
| T3: Test nested validation, composition, negative diagnostics, generic containing types, names, arities and deterministic output | S1,S4 | public interface tests | Implemented; CI pending | PR |
| T4: Document and exercise packed/AOT consumer; verify an applicable Arquitectura scenario after release | S2,S4 | docs and consumers | Implemented; CI and post-release verification pending | PR |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #286. A nested validator is a sibling of the annotated type in reopened partial containing class/struct/record declarations. The annotated type's own arity and constraints and each outer container's type parameters/constraints are retained (the annotated type itself need not be partial because its declaration is not augmented). Only public, internal or protected-internal nested types/containers are supported; file-local, ref-like and non-partial containing declarations are rejected with RESULTCONTRACT001. Existing non-generic nested automatic composition works once the child is in this supported shape; generic child composition (including a type within a generic container) and composed injected dependencies remain outside this issue. Existing top-level behavior is unchanged.
- L3: No local .NET SDK; CI must verify compilation and consumer packaging. No runtime reflection or new dependency. No Entity Framework.

- L4: Implemented sibling emission and validation of containing declarations, deterministic arity-aware nested hints, scoped collision checks, explicit generic composition constraints, and tests for nesting, generics, visibility, escaping, diagnostics, incremental output, async cancellation, packed consumer and AOT. Local SDK remains unavailable; CI is required before merge. No runtime API additions.
