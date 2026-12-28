# EVO-705a — Correlate workflow events with the ambient activity

Objective: add explicitly opt-in correlation of state-free workflow observations with an existing recorded Activity (issue #294).
Branch: feat/evo-705a-workflow-activity. Delivery: stacked draft PR on EVO-405b (#303). Runner: GitHub Release CI (.NET 8–11, AOT).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Evaluate ambient correlation in real consumer and choose bounded opt-in | S1,S2,S3 | design | Done | — |
| T2: Add BCL Activity observer route with no dependency or exporter | S1,S3,S4 | implementation | Implemented; prior full CI passed; renewed CI pending | — |
| T3: Cover parent capture, absence/downsampling, cancellation, bounded tags, no-listener allocations, docs and consumers | S1,S4 | tests/docs | Implemented; prior snapshot and full CI passed; renewed CI pending | — |
| T4: Verify Release CI and applicable Arquitectura scenario after release | S2,S4 | CI and consumer | Prior CI passed; renewed CI and post-release consumer pending | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #294 depends on #287/#303. In Arquitectura commit 0ef6fd586457f1fcadd20744292b84a47e84da6c, ARCHITECTURE.md Observability section records HTTP → mediator → query tracing through existing ResulTus spans and OpenTelemetry; CorrelationIdMiddleware uses Activity.Current TraceId/SpanId. The neutral request preflight/transition is explicitly orchestrated in docs/lab-request-workflow.md. Adding metadata-only operation events to the existing span disambiguates preflight/terminal phases without another source, exporter, runtime dependency, or exposing tenant/request/state/SQL data.
- L3: Explicit ExecuteWithActivityAsync captures Activity.Current once at call entry. If there is no ambient activity or IsAllDataRequested is false, execute through ordinary ExecuteAsync without allocating observation context or tags. Otherwise add exactly one event per enabled workflow observation on that captured activity, using a fixed event name and exactly three fixed tags: operation and phase from finite enums, structural path from the existing observation bounded to 128 characters; use a fixed "overflow" marker if longer. No metric dimensions or span tags, no trace IDs or custom payloads, and no new spans. Existing ambient activity ownership is unchanged; caller controls recording/export. Only opt in for bounded in-process workflows because events are retained until span completion. Existing ExecuteAsync/ExecuteObservedAsync are unchanged; cancellation and errors are preserved.

- L4: Added explicit captured-Activity route and fixed event mapping. Closure creation remains in a separate helper only used when data is requested. Tests cover captured parent even if a step opens another activity, bounded paths/tags, no listener and propagation-only paths, and cancellation identity. Packed consumer and AOT samples execute the recorded route. Snapshot generation and CI pending; no new dependencies or exporter.

- L5: Isolated verification workflow [52166132708](https://github.com/sergteje/ResulTus/actions/runs/52166132708) generated the public snapshot using repository ApiSnapshot --write and executed five focused tests on net10.0 successfully, including disabled allocation shape. Copied the generated lines without alteration. Full branch CI and actual Arquitectura publication/consumer evidence remain pending.

- L6: Prior stacked branch CI [52166602058](https://github.com/sergteje/ResulTus/actions/runs/52166602058) passed all 12 jobs, including packed/compiler consumers, Windows/Linux Native AOT and Docs; dependency review [52166602090](https://github.com/sergteje/ResulTus/actions/runs/52166602090) passed. All 15 checks applicable to the stacked base passed, including GitGuardian. Workflow tests: 72/72 on each .NET 8, 9, 10 and 11. After #303 integration, retarget to main and forward synchronize preserving its observation changes. Renew full combined CI and applicable default-base security checks. Actual Arquitectura consumer verification remains post-release; no package publication or absolute timing claim.
