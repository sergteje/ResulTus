# EVO-103c — Explicit presence for partial updates

Objective: evaluate whether an additional Mapper presence API is needed and verify the existing opt-in alternative (#285).
Branch: docs/evo-103c-explicit-presence. Delivery: evidence PR (no new runtime API or release); Runner: Release CI (local SDK unavailable).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inspect actual update requests, transport and persistence | S1,S2 | Arquitectura commit evidence | Done | This record |
| T2: Design/test absent, null, value and exclusions with existing Mapper API instead of inventing new dependency | S1,S3,S4 | regression tests and packed consumer | Implemented; CI pending | — |
| T3: Clarify supported behavior and decision | S1,S2,S4 | documentation and CI | Docs updated; CI pending | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #285 and parent EVO-103 condition adding a presence API on a concrete consumer need. Inspected Arquitectura master `0ef6fd586457f1fcadd20744292b84a47e84da6c` (tree inventory, ten files ending Endpoints.cs read, no MapPatch or PATCH endpoint found in them; connector searches for MapPatch, HttpMethods.Patch, HttpPatch and JsonPatchDocument returned no matches). This is an observed source inventory, not proof for future endpoints or a claim that every possible transport was analyzed.

### Evidence against adding a new API now

| Consumer | Source evidence at exact commit | Requirement |
|---|---|---|
| Weather | [PUT endpoint](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Weather/Modules.Weather.Api/WeatherEndpoints.cs#L66), [update request](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Weather/Modules.Weather/Contracts/WeatherDtos.cs#L43), [mapper](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Weather/Modules.Weather/Features/Weather/Mapping/WeatherForecastMapper.cs#L20), [update handler](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Weather/Modules.Weather/Features/Weather/Handlers/WeatherForecastHandlers.cs#L88) | Replacement payload reuses create DTO and strict mapper, with separate expected version. Not an in-place partial update. |
| Lab requests | [PUT endpoint](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/LabRequests/Modules.LabRequests.Api/LabRequestsEndpoints.cs#L55), [body](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/LabRequests/Modules.LabRequests/Contracts/LabRequestContracts.cs#L27), [required subject/lines/version](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/LabRequests/Modules.LabRequests/Features/LabRequestValidators.cs#L73), [SQL assignments](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Arquitectura.Database/dbo/Stored%20Procedures/sp_LabRequest_Save.sql#L131) | Full replacement of validated content; Notes may explicitly clear, SQL rechecks permissions/concurrency and writes supplied null. Omitting a nullable field is not a documented leave-unchanged operation. |
| Organization settings | [PUT endpoint](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Organizations/Modules.Organizations.Api/OrganizationsEndpoints.cs#L85), [request](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Organizations/Modules.Organizations/Contracts/OrganizationSettingsContracts.cs#L7), [frontend always submits both values](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Arquitectura.Client/src/components/organizations/OrganizationSettingsPanel.tsx#L33), [service forwards nullable overrides](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/Organizations/Modules.Organizations/Features/OrganizationSettingsService.cs#L23), [SQL writes both values](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Arquitectura.Database/dbo/Stored%20Procedures/sp_Organization_Settings.sql) | Null represents inherited/default settings, not absent. Turning this PUT into a patch with new semantics would be an incompatible consumer change. |
| Grid preferences | [PUT endpoint](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/DataTable/Modules.DataTable.Api/DataTableEndpoints.cs#L65), [full preference document](https://github.com/sergteje/Arquitectura/blob/0ef6fd586457f1fcadd20744292b84a47e84da6c/Modules/DataTable/Modules.DataTable/Contracts/DataTablePreferencesDtos.cs#L39) | Versioned full preference document with a separate DELETE; no per-member omission semantics requested. |

- L3: Existing Mapper can already express per-member presence as an application-owned Boolean marker and [MapCondition] on an in-place Update. False skips the assignment and avoids evaluating that member's getter; true assigns values or clears nullable targets; true with null for a non-nullable target fails. This is separate from [MapSkipNull], which deliberately ignores explicit nulls as well. If a later API requires actual absent JSON vs null, derive markers from deserialization/transport presence rather than inferring from null or trusting a client's arbitrary flags. Use an explicit command shape, and continue treating authorization, optimistic concurrency and atomicity as consumer responsibilities. No Union/ORM reference needed.
- L4: Decision: no additional public Mapper presence wrapper/generator feature in this iteration. The actual consumer contract is full replacement and existing conditional updates meet generic tri-state assignment when the caller provides presence. Revisit only when a specific partial-update consumer demonstrates repeated boilerplate or an unsupported shape. Acceptance is evidence + regression tests of the existing alternative, not a new package or a claim of running Arquitectura. Record as no-new-API determination after CI; no package publication or post-release consumer run is applicable to this docs/test-only change.

- L5: Added public generated-interface regression tests for absent inputs (including skipped getters), explicit null, assigned false/value, non-nullable rejection, identity exclusions under both strict policies, and unchanged [MapSkipNull]. Isolated packed consumer exercises absent/null/value without a new dependency. Documentation now distinguishes conditional presence from null skipping. Release CI pending; no new API snapshot or package version needed because production source is unchanged.
