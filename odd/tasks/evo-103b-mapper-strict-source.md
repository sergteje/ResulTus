# EVO-103b — strict source member coverage

Objective: Add explicit opt-in root source member coverage; preserve legacy mapping.
Branch: feat/evo-103b-strict-source
Issue: #267 (depends on #257/#261)
Delivery: stacked PR against feat/evo-103a-strict-target; integrate after #261.
Test runner: dotnet test tests/ResulTus.Mapper.Tests -c Release; solution CI.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-103b; issue #267: “Recognize actual root readable instance members consumed by constructor, target property/field, explicit dotted/flattened path and conditions; honor explicitly ignored source and require explicit decision for a source otherwise dropped by ignored target.”
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No dependencies or ORM.
- S3 — Issue #267: “Method/type precedence consistent with #257; diagnostics deterministic.”
- S4 — Issue #267: “No automatic reverse mapping, no profiles or dynamic reflection.”

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2,S3,S4 | Attribute and generator | Implemented; CI pending | — |
| T2 | S1,S3 | Tests, API snapshot and docs | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Issue #267 scopes the policy to root source members on supported object creation/update/projection methods. Mark only members used by successful constructor/assignment resolution and active emitted conditions; nested source roots are considered consumed, not recursively audited. Explicit source exclusions account for the excluded member; target exclusions alone do not. Use a distinct opt-in diagnostic so existing callers remain unchanged.
- L3: Class opt-in followed by direct method override, consistent with #261. Stacked against exact #261 head. New checks run only during generator extraction; no runtime code changes.
- L4: Local .NET SDK not available; compilation, tests and packed consumer verification must be confirmed by GitHub Actions. Reviewed the exact parent and focused changed paths; no publication changes.
