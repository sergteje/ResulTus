# EVO-402b — bounded parallel fail-fast traversal

Objective: Add an opt-in bounded fail-fast parallel traversal with deterministic failure selection, preserving the collecting API.
Branch: feat/evo-402b-parallel-fail-fast
Delivery: Independent linked PR for #345; release separately authorized.
Test runner: dotnet test ResulTus.slnx -c Release; exact hosted reusable CI and focused controlled benchmarks.

## Specs

- S1 — Owner: “Procesamiento paralelo con estrategia fail-fast.”

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1 | Public contract, bounded scheduler and deterministic tests | Proven | 74dc613, e68d8f6 |
| T2 | S1 | API snapshot, docs, package skill, packed/AOT consumer | Proven | b4f4f90 |
| T3 | S1 | Synthetic import, Q05 controlled measurements, full reusable CI | Proven | b4f4f90 |

## Log

- L1: “Procesamiento paralelo con estrategia fail-fast.”
- L2: Issue #345, baseline 65142516f5a547f67abfee23ec852749668cd065. No changes to collecting traversal, dependencies or versions. Separate typed and shared-error TraverseParallelFailFastAsync overloads return an ordered read-only success list or one functional failure. Stop admitting when a functional failure is observed; one pre-existing outstanding source read may finish without admitting its element. Signal linked cooperative token, await every admitted projection and dispose source. Lowest index among actual functional failures wins unless caller cancellation or a genuine exception occurs. Internal cooperative cancellation carrying the supplied linked token is not a failure; unrelated OCE propagates. No rollback or partial success report. Null typed errors retain presence independently of payload.

- L3: V1 reusable CI 52655619570 and isolated Q05 52655817018 both failed at compile with CS8619 (generic nullable success tuple). Corrected annotation, preserve actual nullable payload, test it explicitly. No runtime fallback, gate suppression or measurement claim; full V2 proofs required.

- L4: V2 reusable CI 52656169073 built product/tests successfully but AOT Windows/Linux and aggregate packed sample failed CS8604 at SmokeImport success-list access. Added explicit non-null sample assertion. Focused exact V2 run 52657394456/job 162957044971 passed four cases then aborted after 90 seconds of inactivity in the cooperative pending source read. The test-local cancellation witness registration could be disposed by the cancellation continuation before it fired; retain witness registration through traversal in both cooperative source/worker cases. No product edits or skipped assertions; repeat focused and entire reusable CI.
- L5: Q05 exploratory controlled measurement 52656217521/job 162953187883, proof e0a38fb00c27b5a707428f7112df289b238e159c, exact product blob 6770aa2858954fd010667b4992394b8dae84cbe0. Artifact 18200588444 SHA256 3d633f3b973e4c1b6c700b0a9c57efeee9cb5d22829ba378ee1a7876d7885157. BenchmarkDotNet 0.15.8 ShortRun, 18 measured rows, 1024 synthetic rows, AMD EPYC 9V74, .NET SDK 11.0.101, shared Linux runner, high priority not available. Both complete success paths validate consumer checksum; output representations differ (collect report versus success list). No performance claim from one exploratory run; the existing collecting API remains unchanged. Success overhead in synchronous fixture is apparent; any optimization requires independent reproducible proof.

| Degree | Selector | Collect mean (us) / KB | Fail-fast success mean (us) / KB | Fail-fast middle failure mean (us) / KB |
|---:|---|---:|---:|---:|
| 1 | sync | 74.56 / 178.79 | 98.74 / 160.74 | 47.13 / 84.83 |
| 4 | sync | 73.85 / 178.81 | 92.90 / 160.77 | 45.77 / 84.85 |
| 16 | sync | 74.26 / 178.91 | 93.85 / 160.86 | 45.67 / 84.95 |
| 1 | async | 878.06 / 517.26 | 910.13 / 506.36 | 459.49 / 257.96 |
| 4 | async | 448.08 / 303.13 | 487.13 / 287.81 | 270.48 / 148.20 |
| 16 | async | 331.50 / 266.58 | 377.76 / 256.91 | 208.25 / 136.28 |

Middle failure ends early and is not an equivalent workload; do not compare it as a speedup. ShortRun confidence intervals are wide, especially async. Raw benchmark inventory and existing baselines are untouched.

- L6: Focused V3 52658021571/job 162959099837 passed all 16 cases (including formerly hanging cooperative pending-read 2 ms). Reusable V3 52658218610/job 162959741638 passed 9,345 tests, four Collections TFMs with 201 cases each, no warnings/errors, 98.04% Collections lines (1003/1023); AOT Windows/Linux, packed consumers and compiler matrix green. Final SkillGate alone failed because description length 270 exceeded 250. Shortened description only, retaining operation keywords; no product/tests/dependency changes. Full V4 pending.

- L7: Complete V4 reusable CI 52659677476, exact candidate b4f4f90726318a447ce6fda7333d9d66450bf9d8, proof 12b21fc568754491eb842738750994abf2a70de9 (only temporary proof workflow differs). All 12 jobs green, raw build job 162964570832 reports 9,345 passed/0 failed/0 skipped over 84 assembly/TFM combinations, 201 Collections tests each .NET8–11, 0 warnings/errors, 98.04% Collections lines (1003/1023), SkillGate 25/25, SnippetGate 42 docs/253 compiled blocks. Coverage artifact 18203921290 SHA256 373137c6bb795df5103054de23dfa72269c4bd97a4293a98dad0125702153c4f; packed feed 18203138631 SHA256 249a1c8944bfb4fa0913e9d799e40acc1ef13100535cd3c0b324406739319b0f. No package publication or version change. Final feature change is this evidence only; ordinary PR gates remain mandatory.
