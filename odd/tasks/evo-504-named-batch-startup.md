# Named resilience configuration batch (EVO-504 / #353, startup only)

Objective: add opt-in typed, all-or-none configuration validation before named DI registration. Branch: `feat/evo-504-named-batch-startup`. Delivery: separate additive startup PR, `Refs #353` only. Test runner: Release xUnit/VSTest, ordinary reusable CI, isolated mixed package consumer and trim/AOT.

## Specs

- S1 — "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
- S2 — #353: "validate ranges and incompatible combinations as a whole; report safe policy name/field, no secrets."
- S3 — #353: "Preserve existing lifetimes, keyed TryAdd registration and explicit typed AOT path; no reflection claim for configuration binder."
- S4 — Root design decision: a typed named batch validates the first recognized field of each invalid policy using the existing builder, returns only policy identifier and fixed field labels, and does not add descriptors on recognized validation failure. No speculative per-field rule duplication.
- S5 — #353: "No reload implementation unless owner approves operational state reset and repeated case." No release, tag, package version or Core/Resilience runtime code changes in this PR.
- S6 — Owner: "Sí, declara el mínimo Core 1.9.0". Explicitly declare the existing transitive Core runtime dependency directly in the DI package; no additional package identity or direct consumer pin.

## Tasks

| Task | Spec | Scope | Status |
|---|---|---|---|
| T1: Verify current registration and published dependency surface | S1,S2,S3 | Existing builder and #383 evidence | Reviewed |
| T2: Add typed named batch and public issue contract | S2,S3,S4 | DI package only | Implemented, proof pending |
| T3: Exercise all recognized fields, descriptor atomicity and real provider | S2,S3,S4 | DI tests, isolated package consumer and AOT sample | Implemented, proof pending |
| T4: Document limits and verify exact candidate | S1–S6 | API snapshot, docs, skill, normal/mixed proof | V1 mixed failed; V2 proof pending |
| T5: Declare actual Core dependency floor | S6 | DI project reference, package metadata and mixed proof | Authorized/implemented; proof pending |

## Log

- L1 — Owner: "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
- L2 — #383 proved the existing eager single-policy helper rejects incomplete configuration before changing descriptors. It did not add safe aggregate diagnostics; the same path remains unchanged here. #353 remains conditional with separate reload design.
- L3 — Frozen root scope: `TryAddNamedResiliencePolicies(IServiceCollection, IReadOnlyDictionary<string, ResilienceOptions>)` returns the same collection or read-only typed issues, one first invalid field per invalid input in enumeration order. The DI package uses only the existing builder and existing keyed TryAdd semantics. Names are caller-defined non-secret identifiers; diagnostics deliberately discard the option values and exception content. Unexpected exceptions are not converted. Existing key options are still validated; prior registration wins after validation. No reflection or runtime reload.
- L4 — Reviewed DI's existing dependency `ResulTus.Resilience` 1.1.5, repository tag `ddb0be3e9b7834633e1201eaa3b6ed57d8d49fbc`. Both builder/options source blobs match that tag exactly. The mixed proof must verify the real public graph without direct consumer pins or rebuilding that dependency into the candidate feed.

- L5 — Isolated [V1 run 52704901755](https://github.com/sergteje/ResulTus/actions/runs/52704901755) job 163112897168 packed all four TFMs, verified the official `ResulTus.Resilience` 1.1.5 archive (SHA256 `8cc0d8e37ab8e22dfa5ea3ad27ebee8e5017f606922a95d6900f2115b159a9c5`) and compiled the mixed consumer with zero warnings/errors. The restored graph had `ResulTus` 1.8.0 from that published Resilience package, but the new DI typed Result API directly referenced the 1.9.0.0 assembly. The real runtime consumer failed with FileNotFoundException. No consumer pin or retry unchanged can resolve a wrong package floor.
- L6 — Owner explicitly approved "Sí, declara el mínimo Core 1.9.0" (decision received after V1). Add the direct project reference to the current Core 1.9.0 project in DI so the actual nuspec declares its minimum; this does not add a package identity to the transitive graph or change package versions. V2 must verify the official Core and Resilience archives from a fresh restore of a consumer referencing only the unpublished DI candidate. Source/API behavior otherwise unchanged.
