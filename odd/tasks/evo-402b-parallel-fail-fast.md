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
| T1 | S1 | Public contract, bounded scheduler and deterministic tests | Pending | — |
| T2 | S1 | API snapshot, docs, package skill, packed/AOT consumer | Pending | — |
| T3 | S1 | Synthetic import, Q05 controlled measurements, full reusable CI | Pending | — |

## Log

- L1: “Procesamiento paralelo con estrategia fail-fast.”
- L2: Issue #345, baseline 65142516f5a547f67abfee23ec852749668cd065. No changes to collecting traversal, dependencies or versions. Separate typed and shared-error TraverseParallelFailFastAsync overloads return an ordered read-only success list or one functional failure. Stop admitting when a functional failure is observed; one pre-existing outstanding source read may finish without admitting its element. Signal linked cooperative token, await every admitted projection and dispose source. Lowest index among actual functional failures wins unless caller cancellation or a genuine exception occurs. Internal cooperative cancellation carrying the supplied linked token is not a failure; unrelated OCE propagates. No rollback or partial success report. Null typed errors retain presence independently of payload.

- L3: V1 reusable CI 52655619570 and isolated Q05 52655817018 both failed at compile with CS8619 (generic nullable success tuple). Corrected annotation, preserve actual nullable payload, test it explicitly. No runtime fallback, gate suppression or measurement claim; full V2 proofs required.
