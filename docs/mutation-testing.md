# Mutation testing pilot

Mutation testing changes an expression in an instrumented build and checks whether tests
observe the altered behavior. It complements the existing per-package 90% line coverage
gate; it does not replace that gate or prove correctness.

The first pilot deliberately scopes mutations to `ResulTus/Error.cs` and runs the existing
Core test project in Release on net10.0 with VSTest. Stryker.NET 5.2.0 is a local tool,
isolated in the test project manifest, using its .NET 10 runtime. Standard mutation
operators are enabled; there are no ignored mutation kinds or exclusions within Error.cs.
Concurrency is two workers, with the additional timeout set to five seconds per test
session. The initial Actions run discovered 118 tests but failed to capture mutant coverage, then reported no killed mutants. That run is not a valid baseline. Disabling coverage-based optimization alone still reported zero killed in run 52480065473; this is not valid evidence. The pilot now clones the exact clean commit to an external disposable directory and changes only the two copied project files to target net10.0, eliminating potential cross-target test/build assembly mismatch. All C# source and tests remain identical. Every selected mutant is evaluated against the tests. Diagnostic logging is enabled. The workflow has a 30-minute upper bound. The break threshold is zero for this
measurement pilot, not a bypass of CI line coverage or permission to ignore test gaps.

## Reproduce

Install the repository SDK (.NET 11) and .NET 10 runtime. From the repository root:

```bash
bash scripts/run-mutation-pilot.sh
```

The script restores the pinned tool and creates a new external output directory, or accepts
an explicitly supplied empty output directory outside the repository. It runs from an isolated, single-target clone of the clean commit outside the checkout, and checks that the
tracked source diff did not change. The GitHub Actions Mutation pilot workflow can also
be dispatched manually; changes to pilot configuration and tooling trigger the initial
PR validation. The normal CI and release workflow are unchanged.

Evidence consists of the raw HTML and JSON report, run log, commit/SDK/configuration
provenance, the exact project-only normalization patch, and a summary counting every reported status, with a specific killed-mutant
example. The script fails if evidence is missing or no mutation is killed. Timeouts,
compile errors, survivors, and uncovered mutants are not relabeled as killed. The
HTML report's score is for the pilot scope only, not for all of Core or all packages.

## Triage and expansion

Review surviving mutants against the public contract and add focused regression tests
for real gaps. Mark a mutant equivalent only with a documented observable-behavior
argument; compile errors and timeouts need separate investigation. Keep exclusions
explicit and individually justified. Expand to additional Core files, Extensions,
Union and Collections in reviewed increments after measuring cost and compatibility.
Do not enable a numeric PR-wide mutation gate until stable per-package evidence and
owner approval exist.

Configuration reference: [Stryker.NET configuration](https://stryker-mutator.io/docs/stryker-net/configuration/).

The diagnostic pilot uses the existing `ErrorTests.cs` under xUnit 2.9.3 in the disposable clone only. It does not exercise all Core tests or the main xUnit v3 runner. This controlled differential investigates the observed VSTest/xUnit v3 activation issue; no valid baseline is claimed until CI produces killed-mutant evidence.
