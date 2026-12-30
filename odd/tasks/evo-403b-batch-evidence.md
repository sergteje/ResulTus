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
| T1 | S1 | Audit existing API and complete acceptance tests | Pending | — |
| T2 | S1 | Focused synthetic import memory samples and filtered existing benchmark | Pending | — |
| T3 | S1 | Complete reusable CI and ordinary linked PR | Pending | — |

## Log

- L1: “Procesamiento paralelo por lotes con memoria acotada.”
- L2: Issue #346; base 050affc050f00ac7d8d0973384529f655603a024. Existing BatchAsync and TraverseBatchesAsync already implement the requested collecting bounded option: single pass, read one batch before bounded per-batch projections, default degree one, global long offset checked on addition, emitted report snapshots and cancellation/fault propagation. No cross-batch prefetch, no new fail-fast batch API, no new dependencies. Existing tests prove boundaries, out-of-order success, disposal/early break/cancellation, projection fault and 10k/100k synthetic imports. Remaining evidence: all-failed typed nullable errors and duplicate rows, out-of-order completion across offsets and retained reports, explicit enumeration count and source fault after earlier report. Offset overflow is checked in implementation; no fabricated long.MaxValue row execution. Measure existing CollectBatches benchmark only, plus sampled managed heap (not process peak), and preserve all current product code.
