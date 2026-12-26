# EVO-506a — Result endpoint response metadata

Objective: add opt-in Minimal API response metadata for repeated real consumer usage without changing result conversion.
Branch: feat/evo-506a-result-endpoint-metadata
Delivery: #265 via independent linked PR; release separately after validation.
Test runner: dotnet test ResulTus.slnx -c Release; exact CI and packed consumer.

## Specs

- S1 — Owner: “Genial, oye sigue acabando con todo lo de ResulTus que el agente del chat parece que no está disponible”. Continue approved evolution.
- S2 — Owner: “Ojo lanzar una excepción no puede ser salvo para casos excepcionales para todo lo demás patrón result + ROP”. No runtime conversion or expected error changes.
- S3 — Owner: “Si vas a utilizar alguna librería que no esté ya comunícamelo”. Reuse existing ASP.NET Core metadata; no dependency changes.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1 | S1,S2,S3 | Minimal API metadata implementation and mapped endpoint tests | Implemented; exact CI pending | — |
| T2 | S1,S3 | API snapshot, package README, skill, changelog, isolated packed consumer | Implemented; exact CI pending | — |

## Log

- L1: “Genial, oye sigue acabando con todo lo de ResulTus que el agente del chat parece que no está disponible”.
- L2: Issue #265 and EVOLUTION.md approved scope. Actual Arquitectura consumer LabRequestsEndpoints repeats typed success metadata and explicit 400/403/404/409 problem metadata, including 201 Created.
- L3: Two additive helpers for JSON/bodyless success and explicit caller-selected problem statuses; native metadata for each status takes precedence, including native validation schema. No reflection or default conversion changes. Invalid configuration is rejected before attachment, not mapped into a business failure.
- L4: Tests for real route metadata and runtime response, idempotence, mutable input, competing metadata, API Explorer response schemas and validation composition. No new OpenAPI generator dependency; the existing framework reference provides API Explorer. No version bump; CI and packed consumer evidence pending.
- L5: Exact CI for 0244e9b failed on xUnit2031 in three test assertions. Use the predicate overload of Assert.Single; assertion semantics unchanged. Re-run exact CI; no production changes or gate relaxation.
