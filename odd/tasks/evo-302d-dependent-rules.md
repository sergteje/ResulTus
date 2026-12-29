# Explicit prerequisite and dependent validation rules (EVO-302d / #333)

Objective: named, earlier-rule dependencies in fluent Contracts, with stable order and isolated per-execution outcomes.
Branch: feat/evo-302d-dependent-rules. Delivery: independent #333 PR after exact hosted proof; no release or version change.
Test runner: existing Release xUnit v3/VSTest, all supported target frameworks; targeted existing Contracts benchmark if ordinary path changes.

## Specs

- S1 — "Reglas dependientes entre sí."
- S2 — Explicit ordinal identities and prerequisites; reject duplicates, missing/forward/cyclic references before the configured validator executes. Execute each prerequisite once in established order.
- S3 — Failed prerequisites suppress dependent callbacks and duplicate errors; selected dependent with skipped/excluded prerequisite returns typed unavailable issue without auto-inclusion. Preserve scope/cascade, context and cancellation.
- S4 — Existing APIs/behavior, independent concurrent executions, no reflection or mandatory dependencies; packed consumer and API snapshot, scoped comparison when ordinary path changes.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Decide identity namespace, ordering and unavailable semantics | S1,S2,S3 | Current #332 main + #333 | Implemented design | This document |
| T2: Add two preceding-rule modifiers and one-time preflight | S1,S2,S4 | Rule/collection builders + config | Implemented, proof green | 7e8c9b28 |
| T3: Track per-execution outcomes and suppress dependent callbacks | S2,S3,S4 | Dependency-only cache + runner | Implemented, proof green | 24cd1ab3 |
| T4: Regression, packed consumer, API snapshot and docs | S1,S2,S3,S4 | Existing quality surfaces | Implemented, proof green | 1d1a8662 |
| T5: Validate exact candidate and scoped ordinary-path performance | S1,S2,S3,S4 | Hosted proof; only affected existing FixedRule scenario | Proof and comparison passed; ordinary PR CI pending | 4a33c2d7 |

## Log

- L1 — "Reglas dependientes entre sí."
- L2 — #332 is integrated on main 7b3048acac3a90260108a547832c44e4471a0539 with actual CI green. Existing validation configuration freezes under lock and each fluent child obtains its own condition cache. Use ordinal validator-local IDs across all rule sets; no cross-validator identity scope.
- L3 — `WithRuleId` names the preceding rule; `DependsOn` lists existing earlier-rule identities in actual chain/rule execution order. Multiple and repeated prerequisites are deduplicated. Forward/self/cyclic and unknown references fail preflight; duplicate IDs reject. No graph scheduler or expression inference.
- L4 — Per-execution dependency-only cache records named rule outcomes once; ordinary condition cache remains without dependency fields or dictionary. Actual failed/blocked prerequisite wins over skipped/unavailable ones and suppresses dependent callbacks/errors. Selected dependent with unevaluated prerequisite gets `Contract.DependencyUnavailable`, without implicitly evaluating excluded paths/RuleSets. Dependency check precedes own conditions; configured cascade and original cancellation/exception behavior apply.
- L5 — No performance claim until comparable measured evidence; restrict ordinary path comparison to existing Contracts FixedRule scenario and two baseline/candidate passes on one runner, without editing the separate #330 benchmark inventory. No new runtime or test package.

- L6 — Exact [proof 52627727896](https://github.com/sergteje/ResulTus/actions/runs/52627727896) at `4a33c2d7ed4bf0d1066d518cd2ca34eb3b147a2d` reused unmodified CI on candidate `1d1a8662233dce580bbefd7c2b2e3166bfc7d0a8`; only isolated proof workflow added. All 12 reusable CI jobs passed, Release 0 warnings/errors, 9,217 full suite tests across 84 project/TFM combinations without failures or skips. Contracts 213 each net8/9/10/11 (+16 cases), actual unique line coverage 1,115/1,136 (98.15%), unchanged 90% gate. API compatibility, packed/isolated consumers, compiler matrix, Docs, snippets, skills and AOT passed. Coverage report artifact 18187914977 (SHA-256 80e29b8e00cd73b4e46afa0ae56bf6c1a7957fbd689c8089b308fdb06432595a). No public publication. Ordinary PR CI is still required.

## Targeted ordinary-path performance evidence

Same shared Ubuntu 24.04 GitHub-hosted runner, AMD EPYC 7763, four logical processors/two physical cores, SDK 11.0.101, .NET 10 runtime. Existing BenchmarkDotNet DefaultJob, two paired baseline/candidate passes from exact baseline `7b3048acac3a90260108a547832c44e4471a0539` and candidate `1d1a8662233dce580bbefd7c2b2e3166bfc7d0a8`. Only `ContractContextBenchmark.FixedRule` at 16 lines was measured; no other benchmark scenario or inventory modified. Values are mean ± reported error (μs); allocations are the reported managed bytes per operation, not peak memory.

| Scenario | Baseline 1 | Candidate 1 | Baseline 2 | Candidate 2 | Reported allocated (all four) |
|---|---:|---:|---:|---:|---:|
| EarlyFailure | 2.927 ± 0.0363 | 3.099 ± 0.0244 | 3.296 ± 0.0083 | 3.176 ± 0.0140 | 2.75 KB |
| LateFailure | 3.073 ± 0.0290 | 3.203 ± 0.0075 | 2.978 ± 0.0049 | 3.058 ± 0.0140 | 2.83 KB |
| Success | 2.568 ± 0.0144 | 2.575 ± 0.0202 | 2.465 ± 0.0093 | 2.700 ± 0.0135 | 1.91 KB |

LateFailure is modestly slower in both pairs (+4.23%, +2.69%; non-overlapping reported intervals). EarlyFailure changes direction and Success overlaps in the first pair, so neither provides a repeatable comparative conclusion under the charter. Reported allocations are unchanged in all four cases. Benchmark logs report that high-priority scheduling is unavailable; outliers and shared-runner variability limit precision. No broad performance claim. The ordinary cache remains free of dependency fields and dictionaries. A separate duplicate evaluator or generic specialization was rejected because no minimal change has a predictable benefit for this one-rule-per-child benchmark. Record the observed trade-off rather than hiding or overstating it.

Raw comparison [artifact 18190801327](https://github.com/sergteje/ResulTus/actions/runs/52627727896/artifacts/18190801327), 53,530 bytes SHA-256 `f14035e1a68fbd3aa0215e84c0452901e3310e8b6cea6737186de3160c831403`, all 56 ZIP entries CRC-verified, exact stamps and 12 scenario results; expires 2027-01-28. Reproduce the two paired measurements on one host as specified by the proof workflow: `dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*ContractContextBenchmark.FixedRule*'` from each exact revision.
