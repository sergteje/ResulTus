# EVO-304b — Request-scoped validation selection (#336)

## Owner request and scope

- “Te doy vía libre a ti para decidir, sé que tomarás buenas decisiones”
- “Los nugets cuando acabemos con toda evo”
- #336: "Design an opt-in typed selector/provider per request/response, resolved in the actual request scope, that supplies RuleSets, optional path selection and explicit context/culture where the validator supports it."

Base: 7e1aa44635e512ec9b9910df35456e361a4c2bd8. Scope: Contracts.Mediator only, including consumer-owned fixtures, API snapshot, docs and tests. No production dependencies, versions, tags or releases.

## Frozen decisions

- S1 — Resolve optional typed selector only when a validator and mapper exist. No selector or null selection uses the existing validation path. Non-null selection invokes the registered winner (async precedence) through supported fluent or explicit selected-composite path; legacy/generated/nonselected composite fails as configuration error, never silently skips validation.
- S2 — Immutable selection snapshots names and optional paths, captures typed caller context and its read-only culture; no ambient culture updates. A requested path is resolved by each selected fluent validator, so every member of a selected composite must support requested paths. Rules, paths and culture semantics remain those of Contracts. No validator is run twice.
- S3 — Selected composite is opt-in via named factory, sequential original-request validation, deterministic stop-first or collect, mapper once; cancellation observed before/after selector and validators, before next. Exceptions and OCE propagate. Ordinary Result-shaped failure does not project warnings or drop advisory reports; no advisory report channel is added.
- S4 — Existing constructor/interface/API and unconfigured behavior remain unchanged. Candidate isolated proof includes selected API; unchanged mixed-public legacy probe. Current published Contracts lacks selected paths, so the new API is source-ready/candidate-only until upstream package floor is published and canonical mixed proof passes; isolated temporary candidate versions only, no tracked versions and no consumer direct dependency pins.

## Acceptance plan

1. Real scoped DI and generated packed consumer: create/edit RuleSets, concurrent distinct contexts, missing/null selector and legacy winner.
2. Context + path selection, immutable lists, composite ordering/mapper once, stop/collect and no handler after failure, cancellation before/after scope selector and validators, exceptions propagate.
3. Build/test net8–11, API snapshot, compiler and Native AOT/trim proof, full candidate packed consumer; canonical mixed-public minimum separately remains required. No merge on failed proof; report any unverified evidence.

## V1 correction

- Exact source V1 build and tests observed independently in proof run 52718849387; native AOT source fixture failed RESULTMED001 because its private smoke request had no handler. A separate public smoke request/handler pair now executes the actual generated mediator; no analyzer suppression or product change.
- Added explicit legacy null selector, malformed/unresolved path and unknown nonblank RuleSet tests. RuleSet semantics remain upstream: unknown names select no matching chains. No reported warning success channel.

## V2 fixture ordering correction

- Proof 52720277208: ordinary build/tests green (9,863 tests, 45 Contracts.Mediator per net8–11, 0 failures/skips, 183/183 unique lines); future-floor job and docs green. Trimmed/native and packed smoke compiled but failed the existing global GreetTrace.Calls == 2 assertion because the new generated mediator dispatch ran first and the generic tracing behavior also observes its successful dispatch.
- Move only the new selected smoke invocation to the end of the existing smoke assertions, before the original success announcement. Existing GreetTrace assertion and new selected success/failure assertions unchanged. No product edits or gate changes.
