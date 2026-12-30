# Eager named resilience configuration evidence (EVO-504 / #353, startup review stage)

Objective: verify the existing eager registration behavior for ordinary named configuration and document its precise current limits. This partial review references #353; it does not close it.
Base: `f4fc3c23f14a9cd765e96e1fb27c0515e7d3b836`. Delivery: independent test/docs PR only, after exact ordinary reusable proof; no version, release or tag.

## Specs

- S1 — "Validate named DI policy configuration and opt-in safe reload" (#353).
- S2 — Exercise the existing in-memory named configuration overload with valid default/named/per-request registrations and one incomplete ordinary option group.
- S3 — A rejected additional registration must not add its key or remove existing valid registrations. Verify the existing exception field and eagerly observed failure; do not claim new aggregate or name-rich diagnostics.
- S4 — No new product/API, policy execution, reload, host, network, dependencies or version changes. Preserve existing tests and ordinary registration lifetimes. Reload and improved startup diagnostics remain deferred.

## Tasks

| Task | Spec | Scope | Status |
|---|---|---|---|
| T1: Inspect current registration and test surface | S1,S2,S3 | Existing dependency injection tests | Existing evidence found; distinct named incomplete-option case not tested |
| T2: Add exact ordinary functional assertion and documentation | S2,S3,S4 | Tests and README only | Implemented, isolated proof green |
| T3: Verify exact candidate with existing reusable CI | S1–S4 | Release xUnit/VSTest, packed/compiler/AOT and ordinary coverage | Isolated proof green; ordinary CI pending |

## Log

- L1 — #353 explicitly separates startup validation from conditional reload and requires any reload design to await owner approval.
- L2 — Current named options/configuration registrations eagerly construct a policy through the existing builder; factory registrations remain lazy. Existing tests cover default/named/per-request resolution, invalid argument and unsupported timer values. A complete tracked-tree listing of the dependency-injection tests at the base shows only options, factory, and service collection fixtures. The existing named incomplete option-group scenario and descriptor preservation after failure are not asserted together.
- L3 — No product change, new API or release. A valid configuration-only fixture will exercise registration and DI resolution without running policy operations. The outcome will be reported as partial startup evidence, not completion of #353.
- L4 — Added one named configuration regression asserting the existing incomplete circuit option rejection, exact exception field and unchanged descriptor sequence; valid default, named and request-keyed singleton registrations resolve, incomplete key absent. README distinguishes eager first-error validation from lazy factories; no claim of aggregate startup diagnostics or reload. Proof pending.

- L5 — Exact functional candidate `484630335efc94b1368ac4a61379937836ded343` and isolated proof `1524386b8ab2e1b42176c04a08b21c72b27cfa18` differ only by a temporary reusable CI workflow, not part of this PR. [Run 52671135171](https://github.com/sergteje/ResulTus/actions/runs/52671135171) passed all 12 jobs: build/test 9,357 passing / 0 failed / 0 skipped over 84 unique assembly/TFM combinations (coverage reruns excluded); 16/16 DependencyInjection tests per TFM net8–11, 100% (81/81) DependencyInjection line coverage, compiler build zero warnings/errors; docs, packed, AOT Linux and Windows and seven compiler consumer matrix jobs passed. Coverage ZIP18207233195 SHA256 `3c80f80a05811d3ecb8256aa1255af07aea03c0f092596c0fa794cbe94a509aa`; candidate feed ZIP18206834572 SHA256 `ddd107ac124d5ac0f3a1fb4346a3e7168b6539cc425f2e2516885256d42ac5ce`. The synthetic coverage-presentation negative fixture is intentionally separate from the successful authoritative gate.
- L6 — Rebased the exact verified test and README blobs onto actual post-#382 main `299878753a49c8fd5ae5e9f087f1b3fe8445d780`; both base blobs were unchanged compared with the isolated proof base (`0f8be473e046009f4f93f466a478224810d6e08b`, `2c5baf430ac7afc0c2317329ddb8f0f2b0abc6f4`), and the ODD path was absent. The only post-proof change is this ODD provenance. #347 Workflow changes remain from parent untouched; ordinary CI must validate the combined main. No publication or version/tag changes; `Refs #353` only.
