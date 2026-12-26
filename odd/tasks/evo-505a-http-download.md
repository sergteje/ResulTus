# EVO-505a — bounded HTTP downloads

Objective: Explicit success-body streaming into caller-owned destination with an actual byte limit, retaining existing HTTP classification and ownership semantics without retries.
Branch: feat/evo-505a-http-download
Delivery: independent PR and release once verified.
Test runner: dotnet test ResulTus.slnx -c Release; CI if local SDK unavailable.

## Specs

- S1 — Owner: “Perfecto pues al lío”. Implement approved EVO-505 scope from EVOLUTION.md.
- S2 — Owner: “A eso EF No nada relacionado con entity framework, lo odio”. No ORM dependency or integration.
- S3 — Owner: “Pero habrá muchas tareas que se puedan hacer en paralelo o con subagentes eso restaría tiempo real”. Keep isolated edit surfaces and independent validation.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2 | tests and affected source | Implemented; CI pending | — |
| T2 | S1,S3 | documentation, API gate and tests | Implemented; CI pending | — |

## Log

- L1: “Perfecto pues al lío”.
- L2: Owner confirmed issue/PR/merge/release cycle: “Si”. Base ceee789fbc3bc371bf79146db254961e36341ff5.
- L3: Issue #235. Tests added first. Use an opt-in DownloadResultAsync request/destination/long byte-limit API; actual bytes are authoritative rather than Content-Length; zero means empty only. The bounded read copies no more than the limit and probes one extra byte. Use InvalidResponse and InvalidDataException for overflow, preserving the existing failure enum and status.
- L4: Reuse problem conversion and timeout classification. Destination writes are awaited and the caller retains ownership; only the response is disposed (it owns the content's source stream). Custom HttpContent may internally materialize a read stream; documented limitation. No retries, no new dependencies.
- L5: Candidate API snapshot, package skill, docs, changelog and isolated packed consumer updated. SDK absent from local environment; Release tests, snippet gate, API generation and pack/consumer execution must pass in CI. No memory or throughput numbers claimed.
