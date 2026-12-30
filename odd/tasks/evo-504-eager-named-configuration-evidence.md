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
| T2: Add exact ordinary functional assertion and documentation | S2,S3,S4 | Tests and README only | Implemented, proof pending |
| T3: Verify exact candidate with existing reusable CI | S1–S4 | Release xUnit/VSTest, packed/compiler/AOT and ordinary coverage | Pending |

## Log

- L1 — #353 explicitly separates startup validation from conditional reload and requires any reload design to await owner approval.
- L2 — Current named options/configuration registrations eagerly construct a policy through the existing builder; factory registrations remain lazy. Existing tests cover default/named/per-request resolution, invalid argument and unsupported timer values. A complete tracked-tree listing of the dependency-injection tests at the base shows only options, factory, and service collection fixtures. The existing named incomplete option-group scenario and descriptor preservation after failure are not asserted together.
- L3 — No product change, new API or release. A valid configuration-only fixture will exercise registration and DI resolution without running policy operations. The outcome will be reported as partial startup evidence, not completion of #353.
- L4 — Added one named configuration regression asserting the existing incomplete circuit option rejection, exact exception field and unchanged descriptor sequence; valid default, named and request-keyed singleton registrations resolve, incomplete key absent. README distinguishes eager first-error validation from lazy factories; no claim of aggregate startup diagnostics or reload. Proof pending.
