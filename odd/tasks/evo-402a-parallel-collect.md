# EVO-402a — bounded parallel collecting traversal

Objective: Opt-in async collection traversal with bounded concurrency and read-ahead, stable source-order report, and deterministic cleanup on exceptional exit.
Branch: feat/evo-402a-parallel-collect
Delivery: independent PR and release once verified, issue #241.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-402, collecting strategy first.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”.
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base 3a4f0e043e389a7f2fdfcb1bf9501cf6f208e3b8. Issue #241.
- L3: Tests first. Typed and value-tier TraverseParallelAsync overloads return the existing report, with input order and null errors preserved. A sliding indexed task window admits at most the positive degree of parallelism, harvests any completed task and reads the source only when capacity is available. No Task.Run, no retries or new dependency. Collect strategy only.
- L4: A linked token stops admission and signals source/selectors on exceptions; drain all initiated work, dispose enumerator and preserve the first observed exception. Caller cancellation takes precedence. Noncooperative work can delay completion; no rollback or partial report.
- L5: Candidate API snapshot, docs, package skill, changelog and isolated packed consumer updated. SDK absent: Release tests, snippet gate, generated API verification and packed consumer must run in CI. Throughput/allocation benchmarks not run; no numbers claimed.
