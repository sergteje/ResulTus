# Strict Result JSON envelopes

Objective: opt in to unambiguous Result wire validation without breaking existing readers.
Branch: `feat/strict-result-envelope-87`. Delivery: additive, no dependencies, no merge or release.
Test runner: `dotnet test tests/ResulTus.Serialization.Tests/ResulTus.Serialization.Tests.csproj -c Release`, full Release CI and Native AOT smoke.

## Specs

Owner request: "Cuando vas a atacar la 87,89,90,91 y 96?" — issue #87.

- **S1** — Preserve the original registration and metadata constructors, writing and default read semantics.
- **S2** — Strict mode rejects duplicate, unknown and contradictory envelope fields, requires a boolean discriminator and the appropriate payload, permits arbitrary property order and keeps payload null semantics.
- **S3** — Share envelope validation across unit, generic and typed converters, before deserializing either payload. Keep metadata-bound Native AOT independent of the ambient factory.
- **S4** — Test permissive and strict paths, each result tier, source-generated metadata, and the published AOT smoke; update API snapshot, package README, changelog and skill.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S3 | inline | implemented | this commit |
| T2 | S4 | inline | tests and docs authored; CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Cuando vas a atacar la 87,89,90,91 y 96?

### L2 — design

Phase 7 explicitly skips unknown fields; the strict mode is a separate constructor/registration option. Strict validation uses a copy of the streaming reader, skips nested payloads, and validates the whole envelope before invoking a payload converter. Unknown case-sensitive envelope names, including isFailure, are rejected only when opted in. Nested payload validation remains the responsibility of the payload converter. No change to public wire writing.

### L3 — verification

Reviewed the Phase 7 contract, existing tests, provenance of the metadata path and deterministic API snapshot rendering. Local .NET SDK unavailable; unit tests, API snapshot and published trimmed/Native AOT smoke need GitHub Actions validation. No release attempted.
