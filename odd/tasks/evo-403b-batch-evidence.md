# EVO-403b — verify bounded parallel incremental batches

Objective: Complete evidence for bounded parallel incremental collecting traversal already delivered by EVO-403a; no duplicate public API.
Branch: feat/evo-403b-batch-evidence
Delivery: Independent linked test/documentation PR for #346, no version or release.
Test runner: dotnet test ResulTus.slnx -c Release; exact hosted reusable CI and focused existing benchmark.

## Specs

- S1 — Owner: “Procesamiento paralelo por lotes con memoria acotada.”

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1 | Audit existing API and complete acceptance tests | Proven (focused) | b617069, b830208 |
| T2 | S1 | Focused synthetic import memory samples and filtered existing benchmark | Proven | b830208 |
| T3 | S1 | Complete reusable CI and ordinary linked PR | Reusable proof green; ordinary gates required | 7e93947 |

## Log

- L1: “Procesamiento paralelo por lotes con memoria acotada.”
- L2: Issue #346; base 050affc050f00ac7d8d0973384529f655603a024. Existing BatchAsync and TraverseBatchesAsync already implement the requested collecting bounded option: single pass, read one batch before bounded per-batch projections, default degree one, global long offset checked on addition, emitted report snapshots and cancellation/fault propagation. No cross-batch prefetch, no new fail-fast batch API, no new dependencies. Existing tests prove boundaries, out-of-order success, disposal/early break/cancellation, projection fault and 10k/100k synthetic imports. Remaining evidence: all-failed typed nullable errors and duplicate rows, out-of-order completion across offsets and retained reports, explicit enumeration count and source fault after earlier report. Offset overflow is checked in implementation; no fabricated long.MaxValue row execution. Measure existing CollectBatches benchmark only, plus sampled managed heap (not process peak), and preserve all current product code.

- L3: Focused proof 52663857692/job 162978535469, exact feature b8302086b8af887739d09584bd4fac58e985462a, proof 53d22c765c950fe12dfed3393b797d47d07f08bd adds only a temporary workflow. All 15 BatchTraversalTests pass: new all-failed parallel batch/duplicate payloads/global offsets (20 ms), source fault after first report (2 ms). Existing typed mixed/null errors, 0/1/N/N+1, projection fault, read/process cancellation, early break and large streaming fixtures also green. No changes to product/project/API snapshot.
- L4: Same proof measured actual managed heap samples from existing 10k/100k streaming test, forced full collection at start and report samples, batch 128, degree 4, synthetic 10% functional failures. Maximum report size is 128 in both; processed rows and failures asserted. This is sampled live managed heap, not total process memory or transient peak.

| Rows | Maximum report | Managed heap start (B) | Max sampled (B) | Difference (B) |
|---:|---:|---:|---:|---:|
| 10,000 | 128 | 616,896 | 622,680 | 5,784 |
| 100,000 | 128 | 619,192 | 624,840 | 5,648 |

- L5: Existing benchmark only, `--filter '*TraversalReportBenchmark.CollectBatches*'`, run 52663857692/job 162978534990, existing BenchmarkDotNet 0.15.8 DefaultJob, .NET SDK 11.0.101/runtime 10.0.16, Linux Ubuntu24.04.5 Intel Xeon6975P-C shared runner, high priority not available. Exactly four measured rows; existing setup validates all per-batch source offsets, outcomes, full consumption and checksum before timing. Source array is prepared in GlobalSetup (outside measured operation); separate streaming tests establish one bounded batch without full-source materialization. Batch128, degree4, naturally async selector (Task.Yield), mixed scenario failing first/last rows, success output checksum. Artifact 18204267738 SHA256 9d0cf0c51f4492eb0ab22e3e70cbfadea19660e833eb2e6ba943f91e85f5e403.

| Count | Mixed | Mean (us) | Error (us) | Allocated (KB/op) | Approx rows/s (derived) | Approx allocated B/row |
|---:|---|---:|---:|---:|---:|---:|
| 1,024 | No | 897.3 | 11.17 | 298.19 | 1,141,201 | 298.19 |
| 1,024 | Yes | 844.9 | 15.91 | 299.97 | 1,211,978 | 299.97 |
| 16,384 | No | 13,109.7 | 219.74 | 4,763.77 | 1,249,762 | 297.74 |
| 16,384 | Yes | 13,134.4 | 235.15 | 4,820.58 | 1,247,411 | 301.29 |

Total allocations grow with source size because each batch produces tasks and reports; allocation per row remains near 298–301 B in these four measured cases. This is not a measurement of peak memory nor a comparative performance claim or an asserted asymptotic result from one run. Structural bounds are checked by actual source/report/admission instrumentation. Benchmark inventory and product code unchanged; no version or release needed for test/documentation changes.

- L6: Complete reusable V1 proof 52664478305, candidate 7e93947dd9bc3d3470bea7d27cabbdd75b7a3958, proof aa88ab6a3db0587f63f8e789f56e47af31a75788 adds only the temporary workflow. All 12 jobs green, raw build job 162980589596: 9,353 passed/0 failed/0 skipped, 84 assembly/TFM combinations, 203 Collections cases per .NET8–11, 0 warnings/errors, Collections 98.04% lines (1003/1023), SkillGate25/25, SnippetGate42 docs/253 compiled blocks. Coverage artifact18206440069 SHA256 ed7471ca2854fb566a611ff87530fa610941ae11bbde59064cafe026b238e92e; packed feed18205148045 SHA256 ebf622ee5631ec1cfd4d7add50167ecf88a38dfc2e1407e1d33643c6a7ee2c9c. Final feature change is this evidence only. Ordinary gates remain mandatory. No product/package change or release.
