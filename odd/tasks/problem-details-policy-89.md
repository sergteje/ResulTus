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
| T2 | S4 | inline | initial tests, docs and CI passed | `0266824` |
| T3 | S2, S4 | inline | align trace identifier with ASP.NET Core; tests and docs authored; CI pending | this commit |
| T4 | S4 | inline | prepare AspNetCore 1.11.0 and preserve package validation baseline | this commit |

## Log

### L1 — owner request (verbatim)

> Cuando vas a atacar la 87,89,90,91 y 96?

### L2 — design

Existing Phase 5 S4/S7 explicitly preserve Error.Message. Preserve that default; the opt-in policy acts on the final status and does not introduce global mutable state. A route filter is registered before result mapping. Correlation is HttpContext.TraceIdentifier, and logging remains the consumer's responsibility. The policy does not promise to sanitize codes, arbitrary extensions, or other middleware-generated responses.

### L3 — verification

Reviewed the typed result contracts, existing response probe, public-surface renderer, and ASP.NET Core 8 ProblemHttpResult surface. Local .NET SDK is unavailable; the snapshot is derived from the exact declared signatures and tests are unexecuted until GitHub Actions. No release attempted.

### L4 — owner request (follow-up, verbatim)

> Pues arregla ambas. Además de lo que se ha subido a main creo que hay que subir de versión a los paquetes nuget lo mismo con estas 2

### L5 — correlation correction

The default ASP.NET Core ProblemDetails writer on .NET 9 and later uses the current activity ID, with the HTTP request identifier as its fallback. It can overwrite the previous identifier when AddProblemDetails is registered. Use the same expression for the policy, document request logging and writer customization, and exercise the real endpoint wire response with and without AddProblemDetails and an active activity. Preserve detail redaction, the request identifier fallback, and the public API. Prepare AspNetCore 1.11.0 for the new additive API, retaining the already published 1.10.0 package-validation baseline. No release tag or publication is made. CI verification of this follow-up is pending.
