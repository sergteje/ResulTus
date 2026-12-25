# Measure strict JSON envelope readers

Objective: add focused benchmark fixtures without changing serialization behavior.
Branch: `perf/strict-json-envelope-benchmarks`. Delivery: separate PR for #121; no publication.
Test runner: Release benchmark compilation, untimed fixture verification and serialization unit tests.

## Specs

Owner request: "Sigue con el resto de issues y pr que están en el chat de ResulTus" — issue #121.

- **S1** — "Cases compile in Release and have stable names permitting a narrow filter. No benchmark execution in ordinary CI."
- **S2** — "Record payload sizes, nesting, runtime/SDK, machine, commit, invocation, mean, variability, ratios and allocated bytes per operation for any reported results."
- **S3** — "Retain strict rejection before invoking payload converters, unchanged writing and metadata-based AOT behavior. Include correctness tests outside timed code."
- **S4** — "Execute only the focused benchmarks when explicitly authorized by the maintainer under AGENTS.md. Until then label measurements pending."

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S2 | inline | compiled and fixtures validated | this commit |
| T2 | S3 | inline | deterministic preflight tests added | this commit |
| T3 | S4 | inline | measurement deliberately pending | this commit |

## Log

### L1 — owner request (verbatim)

> Sigue con el resto de issues y pr que están en el chat de ResulTus

### L2 — design

Use immutable UTF-8 inputs, two warmed option graphs and paired baseline/strict operations, parameterized
by scenario and metadata path. Keep invalid-read benchmarks distinct and do not infer a performance
regression. Verify semantics through equality of actual round-trip bytes and test observable
payload converter calls before and after strict preflight.

### L3 — validation

Release benchmark project compiled with SDK 11.0.100 with 0 warnings and 0 errors.
Untimed fixture validation passed all 28 scenario/path combinations; it ran the net10.0 build on
the available .NET 11 runtime via major roll-forward. This is a correctness check, not a .NET 10
performance result. Focused StrictEnvelope unit tests passed 32/32 on net11.0 (including four new side-effect cases). Full multi-target unit tests and CI remain the PR gates. No BenchmarkDotNet
measurement or live release was performed.
