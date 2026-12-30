# Core observable creation benchmark correction (#393)

Objective: measure the real escaping result creation/allocation workload, not dead locals optimized away by the JIT. Branch: bench/core-observable-sinks-393. Base: 462d559e08478f72fb16265897c6b9d48df2fac1. Delivery: benchmark-only quality work, separate from published packages; runner: .NET 10 Release BenchmarkDotNet DefaultJob, two same-host sequential passes.

## Specs

- S1 — "Al final de toda la evo stryker como hemos hablado y todos los benchmark de nuevo"
- S2 — Preserve equivalent fixed success value and failure message where the error models permit. Create each result through its existing API and store it in a concrete, typed escaping sink. Do not box or consume result properties in the timed method.
- S3 — Verify every fixture's actual value/error state outside timing. Repeat only the 12 creation and 7 allocation rows, two complete same-host passes; retain raw reports and any warnings. Do not combine old non-escaping timings with corrected measurements or claim a speed win from an indistinguishable row.

## Tasks

| Task | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| Identify dead-local/ZeroMeasurement caveat in original campaign | S1 | read-only evidence | Done | 462d559e |
| Make 19 rows observable and verify untimed fixtures | S2/S3 | isolated benchmark source | Prepared | Candidate |
| Independent review, exact untimed build/fixture, then two paired measurements | S3 | CI proof | Pending | — |

## Log

- L1 — Al final de toda la evo stryker como hemos hablado y todos los benchmark de nuevo
- L2 — Original campaign run 52783130178 core job 163376902484 completed 68 rows. Artifact 18256144839 SHA256 66bdb6b36f18b83d6588e37f721daf18999d642e17d56b4bb009fb1c8675ff13 contains ZeroMeasurement warnings for the non-escaping creation/allocation rows. Preserve those reports as historical evidence, not valid speed comparisons.
- L3 — Both classes now store each result in its own strongly typed instance field and verify the actual contents in GlobalSetup and GlobalCleanup. Every success uses 42; every failure uses the same fixed prebuilt message, with matching code/category where supported. The bare Error row is separate. The allocation ResulTus failure row changes from a non-escaping unit to an escaping generic Result<int> to align with the competitor's generic failure; the old unit row is not silently compared against it. Error representations remain different by library; string construction is excluded equally. No product, dependency, package or release changes. Timing awaits independent review and untimed proof.
