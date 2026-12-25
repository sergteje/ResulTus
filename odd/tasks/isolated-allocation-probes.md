# Isolate allocation measurements from test-host thread reuse

Objective — Keep strict 0 B allocation regressions meaningful and eliminate cross-thread accounting and test-host execution-context residue.
Branch — ci/isolated-allocation-probes
Delivery — separate PR for #163
Runner — xUnit v3 in Release, net8.0 through net11.0, including the coverage pass.

## Specs

S1 — "Pues sigue"

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | #163 shared isolated allocation sensor and migrated probes | implemented | This PR |
| T2 | S1 | #163 fresh thread/context, positive allocation, exception and incomplete ValueTask fixtures | locally verified | This PR |

## Log

L1 — Pues sigue

L2 — The immutable third-audit release commit passed full solution CI, but Mapper.SourceGenerators run 51777569111 and HttpClient run 51777556415 had isolated allocation-gate failures; unchanged-commit reruns passed. The existing Collections allocation sensor documents test-host thread reuse. Promote it into shared test infrastructure, do not flow the test host execution context and capture/rethrow worker exceptions. All Extension and Mediator allocation probes reuse the sensor; preserve the 10,000 measured iterations and exact assertions, with a matching unmeasured warmup. A ValueTask must already be completed on each call; a generated dispatch must complete synchronously and succeed. No timing threshold, minimum-of-retries, disabled runtime optimization, product change or benchmark.

L3 — Before the change, five repeated complete Extensions and five complete Mediator suites passed on local SDK 11.0.100/.NET 11.0.0, so the intermittent historical failure was not reproduced locally; the two release logs remain the observed failure evidence. After the change, all three projects built Release with zero warnings and errors. Five repeated complete runs of Extensions (211 tests), Mediator (41) and Collections (133) passed without failures or skips, including five new sensor cases (dedicated thread and execution context, known positive allocation, worker exception and incomplete warmup/measured ValueTask). This is correctness validation, not a benchmark. Complete four-TFM Release CI and its net10 coverage pass remain mandatory before merge.
