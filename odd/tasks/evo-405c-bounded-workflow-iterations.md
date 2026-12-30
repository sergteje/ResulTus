# EVO-405c — explicit bounded sequential workflow iterations

Objective: Add explicitly bounded sequential RepeatWhile that composes existing workflow nodes and compensation semantics.
Branch: feat/evo-405c-bounded-workflow-iterations
Delivery: Independent linked PR for #347; package publication separately authorized.
Test runner: dotnet test ResulTus.slnx -c Release; exact hosted reusable CI and focused controlled Q05 benchmark.

## Specs

- S1 — Owner: “Iteraciones controladas.”
- S2 — Owner: “Sí, implementa RepeatWhile”. Approved the bounded predicate contract and functional limit failure.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | Additive builders, node, observation paths and deterministic tests | Proven | 9b03e26, dbaeef5 |
| T2 | S1,S2 | API snapshot, docs, existing packed and Native AOT consumer | Proven | 9920caa |
| T3 | S1,S2 | Q05 equivalent success measurement; complete reusable CI | Proven | 9920caa |

## Log

- L1: “Iteraciones controladas.”
- L2: Owner approved: “Sí, implementa RepeatWhile”; root confirmed the exact picker and follow-up. Issue #347, base f4fc3c23f14a9cd765e96e1fb27c0515e7d3b836. One explicit RepeatWhile(condition, maxIterations, body) on both workflow and branch builders; synchronous predicate and mandatory nonnegative maximum. Evaluate predicate before each iteration and after the last admitted body. Initially false succeeds with no body; true at zero or exhausted bound returns stable functional Error.Failure code Workflow.IterationLimitExceeded. Check caller token on both sides of predicate and after awaited body; propagate genuine exceptions and caller OCE using existing policy. Body configured once and snapshotted. Execute existing nodes with same compensation stack and progress; reverse exactly once under existing functional/exceptional policy, with existing last successful state semantics. Append observation Loop after existing enum members; child paths use zero-based iteration index and existing node positions, no state values or per-iteration mutable plan state. No async predicates, retry, parallelism, new dependency, version or release.

- L3: Focused proof 52671164073/job 163002556461, candidate 9920caaf61bbd29dbf794941139815db90daacef, proof 58cd558d8b77d6fa19f2256eba98b4ef4288a1a2 adds only temporary workflow. All 91 Workflow tests in net10.0 pass, including 19 new cases: 0/1/N/max, early termination, exact compensation ordering and recovery, failed compensation suppression, cancellation before/during/after callback, original predicate/body faults with both policies, concurrent immutable nested loops and observation paths. Existing legacy tests remain unchanged.
- L4: Q05 exploratory controlled measurement 52671218621/job 163002739837, proof a3ad5f2ddcd760c4d8706df2329bf9e934247876 adds temporary benchmark fixture/runner/workflow only. Product exact candidate unchanged. Artifact 18206599626 SHA256 298bf15485decfb5eb8384afcd90d9ebef91126bfe9fd4dcdfd8141012f7658d. BDN0.15.8 ShortRun, .NET SDK11.0.101/runtime10.0.16, Linux shared Intel Xeon6975P-C 2.70GHz, high-priority execution unavailable. Twelve measured rows: flattened prebuilt same-number synchronous state increments versus bounded predicate/loop body, identical final state checked in Setup, observed/nonobserved. Plan construction is outside measured operation. The loop performs additional predicate checks/nested runner calls; observed loop additionally emits loop boundary and longer structural paths, so observed diagnostics are intentionally not identical.

| Iterations | Observed | Flattened mean (ns) / allocated B | BoundedLoop mean (ns) / allocated B |
|---:|:---:|---:|---:|
| 1 | No | 100.75 / 32 | 184.76 / 32 |
| 4 | No | 90.53 / 32 | 348.13 / 32 |
| 16 | No | 136.85 / 104 | 969.36 / 104 |
| 1 | Yes | 153.89 / 64 | 314.04 / 176 |
| 4 | Yes | 335.56 / 64 | 732.66 / 512 |
| 16 | Yes | 1,048.44 / 136 | 2,078.05 / 1,928 |

Observed metadata costs are opt-in. Non-observed allocation totals are unchanged in these six paired measurements, with added mean time under one microsecond even at 16 iterations of this trivial workload. Relative overhead can be substantial on such small operations; no performance improvement or cross-run comparison claim, no duplicated runner optimization based on one exploratory pass. Ordinary benchmark inventory unchanged.

- L5: Complete reusable V1 proof 52671292674 candidate 9920caaf61bbd29dbf794941139815db90daacef, proof 96d7939b0e588112b3f21a86e6ab41fb96aa5ed4 adds only the temporary workflow. All 12 jobs green, raw build job 163002986827 reports 9,429 passed/0 failed/0 skipped over 84 assembly/TFM combinations, Workflow91 each .NET8–11, 0 warnings/errors, Workflow99.04% lines (413/417), SkillGate25/25, SnippetGate42 docs/255 blocks, packed consumers and Native AOT Windows/Linux green. Coverage 18207757678 SHA256 5928f8b1ba151e7b94fc817fc2f21b391d038f46f1b6eccd3f19ff84feb1445c; packed feed 18208825794 SHA256 8d02f367e47ee15cde38a03515a03f1944fe6319d3bf2b76f4ee54032e7671f7. Final candidate difference is this evidence only; ordinary PR gates remain mandatory. No package version, dependency or release change.
