# Compose multiple request validators

Objective: allow opt-in ordered sequential validation of requests.
Branch: feat/evo-304-multi-validation. Delivery: draft PR #283. Runner: GitHub CI; local SDK unavailable.

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| Ordered opt-in composition | S1,S2,S3 | implementation and tests | Draft | PR |
| Scoped consumer and public API | S2 | tests, docs and snapshot | Draft; further coverage required | PR |
| CI and Arquitectura integration | S2 | CI and consumer | Pending | — |

## Log

- L1: "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- L2: Owner authorized issues and verification in Arquitectura. Existing Arquitectura bridge registers validator and logging mapper independently; this design permits retaining that mapper while the composite is scoped.
- L3: Draft only. Full concurrent scope tests, packed consumer, AOT and release verification are pending. The local .NET SDK is unavailable.

- L4: The owner requested corrections and completion after reviewing the evolution. The validator interfaces specify the original instance on success and the existing mediator behavior forwards that original request. Composite validators therefore each inspect the original request; a regression test documents that replacement success values do not transform the request.
- L5: XML documentation was added to the public test surface after CI reported CS1591. API snapshot generation is being executed on an isolated CI branch using the repository ApiSnapshot tool because the local SDK is unavailable.
