# Nested structural LINQ projections (EVO-102b / #338)

Objective: inline acyclic conventional nested DTO construction inside existing structural projection expressions, without query execution or runtime helpers.
Branch: feat/evo-102b-nested-projections. Delivery: independent #338 PR after exact hosted proof; no release or version change.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; packed/compiler matrix and supported AOT expression construction.

## Specs

- S1 — "Proyecciones LINQ más expresivas."
- S2 — Inline conventional nested reference DTO construction (source class/interface, concrete target class/record) through existing constructor/member mapping. Existing scalar/condition/nullable path behavior and output remain unchanged. Null nested leaves or intermediate paths and false conditions produce the destination default.
- S3 — Structural expression nodes only, no executable mapping helper, Compile, Invoke, AsEnumerable, collection transform or client-side execution. No new attributes, runtime APIs, ORM or provider-specific translation guarantee.
- S4 — Reject recursive/unbounded constructed type pairs, applicable custom/user-defined conversions, unsupported ref-like/ref-return/pointer/collection/Union paths, and unconstructible nested targets with existing diagnostics instead of falling back to an ordinary map.
- S5 — Real expression visitor compares structure, constructor/null/conditional output matches manual reference, instrumented source proves deferred enumeration, old scalar shape and negative MAP008 cases remain. Packed consumers and supported AOT construction.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide bounded expression subset | S1,S2,S3,S4 | Existing #378 main and #338 | Design agreed | This document |
| T2: Add projection-only nested expression construction and cycle guard | S1,S2,S3,S4 | Mapper.SourceGenerators only | Implemented, proof green | 4acc0490 |
| T3: Structural/deferred/negative regressions | S2,S3,S4,S5 | Existing Mapper tests | Implemented, proof green | 63b78ab7 |
| T4: Packed/AOT fixture and docs/skill/changelog | S1,S3,S5 | Existing supported surfaces | Implemented, proof green | 3e7a9bbc |
| T5: Validate exact candidate | S1–S5 | Hosted proof and ordinary gates | Full proof green; ordinary CI pending | e8db7fd3 |

## Log

- L1 — "Proyecciones LINQ más expresivas."
- L2 — #378 actual main 154240a31a05c58102e13ce5e67c3d64939b96a6 is green. Current BuildProjectionBody calls BuildObjectMapping(projection:true); ConvertProjectionPath rejects every nested object-valued member. Existing scalar nullable-intermediate guards use expression-tree-safe comparison and destination defaults; conditions already map bool source to conditional target assignment. Extend only the nested branch, reusing existing constructor and writable member selection with conventional empty child configuration.
- L3 — Nested source class/interface and concrete class/record target only; dependency-free ordinary mappings are unaffected, no new runtime APIs or attributes. Unsupported collections, unions, scalar/custom/user-defined conversions and ref-like paths keep RESULTMAP008. Use a projection-local original-definition pair ancestry to stop cycles/expanding generic graph; no ordinary runtime graph helpers. Nullable source leaf/intermediate returns default destination. Getter purity assumption remains, because guard and nested member access may evaluate getter more than once.
- L4 — Expression construction does not execute or enumerate any query. Consumer passes it to IQueryable.Select; the provider decides supported evaluation. AOT proof covers construction only, not expression compilation or runtime query-provider translation. No ORM or EF.

- L5 — V1 [52649654720](https://github.com/sergteje/ResulTus/actions/runs/52649654720) failed both trim/Native AOT jobs on the newly added property-initializer expression-construction fixture. Linux job 162931530554 reports IL2026 on compiler-emitted Expression.Bind(MethodInfo,Expression), with RequiresUnreferencedCode for property metadata. This is a BCL/compiler trim boundary, not a reason to suppress warnings. Keep ordinary JIT member-initializer coverage; use a by-value constructor-only nested DTO expression shape for supported AOT construction and rerun full proof. No product or gate change for the AOT fixture correction.

- L6 — V1 full build/test job 162931530353 passed 9,281 tests (Mapper 161 each net8–11) / 0 failures / 0 skips and zero build warnings/errors; Mapper coverage 40/40 (100%). All six focused nested expression cases passed. Packed-consumer job 162931530409 also reached the aggregate trimmed AOT sample and failed on the exact same SmokeProjectionMapper Expression.Bind IL2026, so compiler matrix was skipped in this failed run. Constructor-only AOT fixture keeps the separate ordinary packed/member-initializer query fixture unchanged. Rerun full reusable CI; no implementation or gate changes.

- L7 — Corrected exact functional candidate 7c507cfa52badb9e0d8e7eec8a6220fbb10a8761, isolated proof e8db7fd3441b41b7a3bb1cb80c3a3d618df573bf differs solely by temporary reusable CI workflow. [Run 52650797199](https://github.com/sergteje/ResulTus/actions/runs/52650797199) passed all 12 jobs including actual ordinary packed nested projection, compiler matrix and both Windows/Linux trim/Native AOT constructor-only expression construction. Raw job 162935294303: 9,281 tests, no failures or skips across 84 project/TFM combinations, zero build warnings/errors, Mapper 161 per net8–11 and 40/40 lines (100%). Coverage artifact 18199761461 SHA256 33cc538fe06aae35961d8068bac3d5d78d68e46dc7d39fbb3ba292b9097aed10; packed feed 18199826150 SHA256 35feaf4fd90f5f540c5fc6954bde1b2ceff7feae2481699c014adc21b0682316. Legacy scalar result/shape and MAP008 negatives pass unchanged. No property-initializer trim suppression, provider-specific translation or runtime performance claim.
