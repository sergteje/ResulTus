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
| T2: Add typed named batch and public issue contract | S2,S3,S4 | DI package only | Implemented; V2 exact ordinary/mixed proof green |
| T3: Exercise all recognized fields, descriptor atomicity and real provider | S2,S3,S4 | DI tests, isolated package consumer and AOT sample | Implemented; V2 exact ordinary/mixed proof green |
| T4: Document limits and verify exact candidate | S1–S6 | API snapshot, docs, skill, normal/mixed proof | V1 mixed failed; V2 exact proof green |
| T5: Declare actual Core dependency floor | S6 | DI project reference, package metadata and mixed proof | Authorized/implemented; exact mixed V2 green |

## Log

- L1 — Owner: "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
- L2 — #383 proved the existing eager single-policy helper rejects incomplete configuration before changing descriptors. It did not add safe aggregate diagnostics; the same path remains unchanged here. #353 remains conditional with separate reload design.
- L3 — Frozen root scope: `TryAddNamedResiliencePolicies(IServiceCollection, IReadOnlyDictionary<string, ResilienceOptions>)` returns the same collection or read-only typed issues, one first invalid field per invalid input in enumeration order. The DI package uses only the existing builder and existing keyed TryAdd semantics. Names are caller-defined non-secret identifiers; diagnostics deliberately discard the option values and exception content. Unexpected exceptions are not converted. Existing key options are still validated; prior registration wins after validation. No reflection or runtime reload.
- L4 — Reviewed DI's existing dependency `ResulTus.Resilience` 1.1.5, repository tag `ddb0be3e9b7834633e1201eaa3b6ed57d8d49fbc`. Both builder/options source blobs match that tag exactly. The mixed proof must verify the real public graph without direct consumer pins or rebuilding that dependency into the candidate feed.

- L5 — Isolated [V1 run 52704901755](https://github.com/sergteje/ResulTus/actions/runs/52704901755) job 163112897168 packed all four TFMs, verified the official `ResulTus.Resilience` 1.1.5 archive (SHA256 `8cc0d8e37ab8e22dfa5ea3ad27ebee8e5017f606922a95d6900f2115b159a9c5`) and compiled the mixed consumer with zero warnings/errors. The restored graph had `ResulTus` 1.8.0 from that published Resilience package, but the new DI typed Result API directly referenced the 1.9.0.0 assembly. The real runtime consumer failed with FileNotFoundException. No consumer pin or retry unchanged can resolve a wrong package floor.
- L6 — Owner explicitly approved "Sí, declara el mínimo Core 1.9.0" (decision received after V1). Add the direct project reference to the current Core 1.9.0 project in DI so the actual nuspec declares its minimum; this does not add a package identity to the transitive graph or change package versions. V2 must verify the official Core and Resilience archives from a fresh restore of a consumer referencing only the unpublished DI candidate. Source/API behavior otherwise unchanged.

- L7 — Exact V2 functional candidate `102566853c8f4b5d54145f207b58ea24468e82ff`, tree `ee0f33aa70daffb28a281fb16d88eac00ac8b746`. Isolated proof `621c63a53ab04a1bffbeab988f28e4fe1b68ecca` adds only a temporary reproducible CI workflow to that tree. [Run 52705351245](https://github.com/sergteje/ResulTus/actions/runs/52705351245) passed 13/13 jobs (12 ordinary, one mixed). Build/test job 163114367220 reports 9,517 passed / 0 failed / 0 skipped over 84 unique assembly/TFM combinations, excluding coverage reruns; 20/20 DI tests on each net8–11, compiler 0 warnings/errors. Authoritative DI coverage 98.33% (118/120), above unchanged 90% gate; synthetic coverage fixture rows are separate. Documentation snippet gate compiled 257 blocks in 42 documents, none excluded. Both Windows and Linux source trim/Native AOT samples execute the new typed batch; the real net8 isolated packed DI consumer passed, and the total packed gate reports 25/25 packages. All seven compiler-package jobs passed. GitHub-reported coverage artifact 18221887985 SHA256 `51c952a107cba1b8d17a933aec7431f84a43fddcab09f7113c37e8701016e89b` and packed feed 18222655665 SHA256 `01077c9e6ffdace87a121c8b4370db2c2c9ef2041a1273967ec4e5dbe6ae4267`.
- L8 — V2 mixed-public job 163114366647 verified all four nuspec groups explicitly declare `ResulTus` 1.9.0 and `ResulTus.Resilience` 1.1.5. The fresh net10 consumer directly references only the unpublished DI package `1.1.1-evo504.52705351245.1`; its restored graph is exactly those three packages. Installed official Resilience and Core archives matched downloaded official NuGet archives byte-for-byte, SHA256 `8cc0d8e37ab8e22dfa5ea3ad27ebee8e5017f606922a95d6900f2115b159a9c5` and `7632f1e7056763dbd337ce69f936bbf89e2b73e8ac40521ba9de77546406abfe` respectively. The installed DI archive matched the candidate SHA256 `23ab2aa05af269e093e2123a27e7c6910ccd4bd40f71b0f7f9b19910428e827d`. Build completed with 0 warnings/errors and actual fixture execution exited successfully, resolving the V1 package-floor failure without consumer pins. No publication or product version changes. Only this evidence document changes after the exact proof; the temporary proof workflow is not part of the feature branch.
