# EVO-505b — Evaluate per-call typed HTTP success body limits

Objective: resolve issue #289 by checking real demand and existing safety boundaries.
Branch: docs/evo-505b-http-body-limit-evaluation. Delivery: evaluation and regression PR. Runner: Release CI.

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inventory current caps and failure/ownership behavior | S1,S3 | source/tests | Done | PR |
| T2: Check Arquitectura for an actual per-call typed-body use | S2 | consumer inventory | Done | PR |
| T3: Document decision and add exact limit regression | S1,S3 | docs/tests | Verified | `2d6987e6120808c3f05890febd23e25959bf6d77` |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Current typed `SendResultAsync` uses headers-only completion, buffering successful bodies under `min(HttpClient.MaxResponseContentBufferSize, Array.MaxLength)`; the existing exception/classification for overflow is Transport. Error JSON has its own per-call budget with effective client cap; raw send preserves HttpClient buffering/ownership. Standalone typed `ToResultAsync` streams a caller-owned response with no additional success-body cap; the caller owns its prior buffering and lifetime. DownloadResultAsync accepts an independent actual-byte destination budget; this is not typed JSON deserialization.
- L3: Existing tests in ProblemDetailsBufferTests cover absent/misleading lengths, over-limit, cancellation, disposal, separate error budget, metadata/options routes, timeouts and I/O; DownloadResultTests covers exact/oversized streaming and cancellation. Add an exact success-body boundary for both typed routes with/without Content-Length.
- L4: Arquitectura master at `0ef6fd586457f1fcadd20744292b84a47e84da6c`: Directory.Packages.props does not declare ResulTus.HttpClient; repository search found no SendResultAsync use. ROADMAP.md explicitly defers HttpClient adoption until Weather ExternalSync or another outbound integration; odd/tasks/resul-tus-ecosystem.md records deliberate non-adoption. There is no demonstrated case requiring different typed JSON caps per request on one client. This is a bounded repository inventory, not proof that no external user needs the feature.
- L5: Decision: do not introduce a new public overload or change defaults in this iteration. Existing caller-controlled per-client cap and bounded download cover the demonstrated workflows. Reopen when a concrete outbound typed JSON use requires heterogeneous per-request caps or a caller-owned response needs bounded parse; then preserve status/transport distinction, ownership, cancellation and AOT. No new package, dependency, retry or performance claim.

- L6: Exact evidence head `2d6987e6120808c3f05890febd23e25959bf6d77` passed [Release CI 52165816852](https://github.com/sergteje/ResulTus/actions/runs/52165816852) (12/12 jobs), [dependency review 52165816824](https://github.com/sergteje/ResulTus/actions/runs/52165816824) and all 18 raw checks including CodeQL and GitGuardian. HttpClient test logs: 150 passed on net8.0, 153 passed on each net9.0, net10.0 and net11.0, zero failed/skipped; includes four exact-limit success combinations. Packed consumers, Windows trimmed and Linux Native AOT smoke, compiler matrix and docs gates passed. No source runtime/API/package-version changes; this is CI evidence rather than a local run. Current accepted main `035c80fd6959abf7d57b457ba3c4da4ac4535194` did not change HttpClient source/tests since the previous base; its forward-merged candidate with this evidence must pass fresh CI before merge. No publication or post-release consumer run is applicable to this docs/test-only decision.
