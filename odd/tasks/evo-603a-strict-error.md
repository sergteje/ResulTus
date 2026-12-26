# EVO-603a — opt-in strict Error deserialization
Objective: Add strict recognized-member duplicate rejection for Error, without changing defaults or serialization output.
Branch: feat/evo-603a-strict-error
Delivery: issue #236, independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement the approved feature from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Candidate ready; CI pending | — |

## Log

- L1: “Perfecto pues al lío”
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base ceee789fbc3bc371bf79146db254961e36341ff5.
- L3: Issue #236; tests authored before runtime source edits. Chose separate immutable Error read flags. Reject duplicate recognized case-sensitive members (including escaped names), optionally reject unknown members. Existing readers and writers unchanged by default. Opt-in shape errors use JsonException without echoing invalid type names.
- L4: Propagated the policy to standalone Error, embedded unit/Result<T> Error and metadata-bound Result<T>; arbitrary typed payloads retain converter/JsonTypeInfo ownership. Error tracking is one streaming pass with a three-bit local member mask, no global switch. Union, recursive payload scanning and benchmarks are excluded.
- L5: Local dotnet SDK is unavailable; code and API candidate were reviewed statically. Tests, coverage, compatibility and source-generated metadata verification pending CI; no version bump, no AOT or performance claim.
