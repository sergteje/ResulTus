# ProblemDetails server detail policy

Objective: opt into production-safe 5xx detail omission without changing existing result adapters.
Branch: `feat/problem-details-policy-89`. Delivery: additive, no dependency, no merge or release.
Test runner: `dotnet test tests/ResulTus.AspNetCore.Tests/ResulTus.AspNetCore.Tests.csproj -c Release`, full Release CI including ApiCompat.

## Specs

Owner request: "Cuando vas a atacar la 87,89,90,91 y 96?" — issue #89.

- **S1** — Preserve the original HTTP and MVC conversions and all current selectors; the new policy is explicit and opt-in.
- **S2** — Applied to a problem, omit detail for actual status 500–599 unless explicitly enabled for diagnostics; preserve status and code, add request trace identifier. Leave 4xx and successes untouched.
- **S3** — Expose direct Minimal API and both MVC response overloads, and an endpoint filter registration usable before result mapping. No reflection or new dependencies.
- **S4** — Test public responses, selectors, 4xx, 5xx, diagnostic mode, successful and legacy behavior; update API snapshot, package README, changelog and consumer skill.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S3 | inline | implemented | this commit |
| T2 | S4 | inline | tests and docs authored; CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Cuando vas a atacar la 87,89,90,91 y 96?

### L2 — design

Existing Phase 5 S4/S7 explicitly preserve Error.Message. Preserve that default; the opt-in policy acts on the final status and does not introduce global mutable state. A route filter is registered before result mapping. Correlation is HttpContext.TraceIdentifier, and logging remains the consumer's responsibility. The policy does not promise to sanitize codes, arbitrary extensions, or other middleware-generated responses.

### L3 — verification

Reviewed the typed result contracts, existing response probe, public-surface renderer, and ASP.NET Core 8 ProblemHttpResult surface. Local .NET SDK is unavailable; the snapshot is derived from the exact declared signatures and tests are unexecuted until GitHub Actions. No release attempted.
