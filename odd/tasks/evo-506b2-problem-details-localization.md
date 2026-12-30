# EVO-506b2 — Opt-in ProblemDetails localization (#342)

Objective: localize human-facing error text while retaining existing status, code, validation paths, trace and redaction contracts.
Branch: `feat/evo-506b2-problem-details-localization`; base `98565e6d22a7c6603c166ec31fd981f9f1239078` (#341).
Delivery: separate additive candidate with exact Release CI, xUnit net8–11, packed consumer and supported Native AOT witness. No release, dependency or workflow gate change.

## Specs

- S1 — Owner: "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
- S2 — #342: "Define explicit translator/provider with request culture and fallback; preserve Error.Code, ErrorType, HTTP status, trace ID and validation field paths."
- S3 — #342: "Separate safe title/detail translation from raw Error.Message; no translation exposes previously redacted 5xx text or arbitrary extension fields."
- S4 — #342: "Support validation field messages through explicit projection only, no implicit global CurrentCulture mutation."
- S5 — #342: "Two cultures and fallback in actual concurrent HTTP requests; status/code stable, no mutation or leakage across requests." Also retain legacy output without provider; exceptions including cancellation propagate and no new mandatory dependency.

## Tasks

| Task | Specs | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1–S5 | Freeze independent additive public provider, precedence and boundary | Complete | This ODD |
| T2 | S2–S4 | Failure-only HTTP/MVC adapters; existing closed filters | Implemented, proof pending | This candidate |
| T3 | S2–S5 | Public tests, actual mapped request serialization and concurrency | Implemented, proof pending | This candidate |
| T4 | S1–S5 | Docs, API, packed and Native AOT witnesses | Implemented, proof pending | This candidate |
| T5 | S2–S5 | Full Release verification, compatibility and evidence | Pending | — |

## Log

- L1 — "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
- L2 — Root decision: keep localizer independent of #341 mapping, use normal DI registration, endpoint metadata and optional per-call provider, in that precedence. Context-aware failure-only Error/ValidationErrors adapters; closed Result filters localize failures without changing success. Context-free existing adapters unchanged.
- L3 — Provider receives only code, error type, final 4xx status and read-only request UI culture (request feature, otherwise current UI culture read-only); validation explicitly passes only the existing optional issue code and culture. No Error object, raw message, request, field path or extensions in provider input. Null/blank translations indicate missing; ordinary fallback retains reason phrase and omits raw detail, validation fallback retains its already-public original field message. No wire fields added; no change to diagnostic server redaction opt-in. Non-4xx including mapped 5xx bypasses provider even if a localizer is registered. Exceptions from provider propagate unchanged. No global culture mutation, no built-in resources.
- L4 — Reuse current framework request pipeline / serialization, existing ProblemDetails factories, validation grouping and #341 status selector. Request-specific state only; no reflection or implicit resources lookup. Existing direct adapters/production redaction remain unchanged.

- L5 — Candidate implements the explicit provider and four failure-only adapters, plus the three existing filters' failure path. Standard ASP.NET in-process mapped request delegates run concurrently with distinct request features, and real MVC endpoint delegates serialize the response; no listener or external network needed. Public interface tests and isolated ordinary/Native AOT package witnesses prepared. Attached read-only environment has no .NET SDK; proof must verify build, test, snippets, API, packaging and AOT against exact candidate. No performance claim.

- L6 — V1 [proof 52708155953](https://github.com/sergteje/ResulTus/actions/runs/52708155953) passed docs and both existing AOT sample jobs, but build and packed-consumer solution builds failed at the two test route overloads (CS1929/ASP0016 on all four target frameworks before test execution). V2 fixes route binding by explicitly typing the asynchronous handlers as Func<HttpContext, Task<Result<int>>> so ASP.NET uses its value-returning Delegate overload. No production change or suppression. Independent review additionally requested a real MVC final mapped 503 witness using a throwing localizer factory, asserting redaction, status, code and trace. Added that focused test; the product source/API/docs remain identical.
