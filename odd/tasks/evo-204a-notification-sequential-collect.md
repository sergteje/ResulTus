# EVO-204a — opt-in sequential collect notifications

Objective: Add a typed, opt-in notification strategy that continues after ordinary failures and aggregates in registration order; retain the default stop-first API.
Branch: feat/evo-204a-notification-sequential-collect
Delivery: Independent PR stacked on #251; review and merge only after #251.
Test runner: dotnet test ResulTus.slnx -c Release; packed-consumer and AOT smoke gates.

## Specs

- S1 — Owner: “Adelante hasta el punto 6”. Implement approved EVO-204a (issue #270) using a distinct interface and generated sequential dispatch; preserve default behavior and module selection.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM integrations or additional dependencies.
- S3 — Owner: “Venga con las de ResulTus”. Deliver in an isolated branch with tests, API snapshot and docs.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | compatible API and generated dispatcher | Implemented; CI pending | — |
| T2 | S1,S2 | behavior and real DI/module tests | Implemented; CI pending | — |
| T3 | S1,S3 | documentation, API snapshot, package and AOT smoke | Implemented; CI pending | — |

## Log

- L1: “Adelante hasta el punto 6”
- L2: Issue #270 requests sequential collection, deterministic failure ordering and cancellation propagation, with #251 as a prerequisite. Based on c79c53237a1b87df89cee72b9d1f24221b7dcfca of #251.
- L3: New ICollectingNotificationPublisher opt-in interface and PublishCollecting method reuse exactly the existing handler fields and selected deterministic sequence. Ordinary exceptions are observed and appended lazily in order; an AggregateException containing the original objects is thrown even for a single failure. Caller cancellation is checked before, between and after subscriber invocations; any OperationCanceledException is rethrown, not collected. Cancellation takes precedence over accumulated ordinary faults. The default Publish method is unchanged.
- L4: Added public-interface tests for synchronous and asynchronous failure, later success, original default stop-first, no subscribers, pre-cancellation, cancellation during a handler, non-caller cancellation and actual singleton/scoped/transient registrations with module exclusion. Added packed-consumer and AOT smoke use and candidate snapshot.
- L5: Local SDK unavailable. No locally observed RED/GREEN, package build, Native AOT or performance measurement. CI required. No benchmark or allocation numbers claimed.
- L6: Compatibility hardening: the generator probes the referenced runtime type and emits the separate interface, generated chain and registration only when the runtime contains it. Added a Roslyn compilation test against a minimal prior-runtime API contract to ensure a generator-only upgrade keeps standard publication compiling.
