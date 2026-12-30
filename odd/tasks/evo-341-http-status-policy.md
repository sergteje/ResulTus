# EVO-506b — Explicit HTTP status policies

Objective: configure immutable application and endpoint HTTP error-status rules while preserving every existing Result conversion tier.
Branch: feat/evo-341-http-status-policy
Delivery: one feature PR for #341; no package version, publication or new shipped dependency.
Test runner: dotnet test ResulTus.slnx -c Release; existing API, snippet, packed and AOT CI.

## Specs

- S1 — "Sí, implementa #341". Owner approved contextual rules with per-call > endpoint > application > default; exact code before category at each level.
- S2 — #341: "Design an additive immutable policy/registration mechanism, available for minimal API and MVC via explicit adapter/configuration." Validate status ranges and conflicts, preserve existing success and validation shapes.
- S3 — #341: "Default policy remains existing behavior; opt-in production policy redacts 5xx detail and never exposes arbitrary error state." Keep explicit redaction composition, no default change, no reflection or inference.
- S4 — #341: "Actual WebApplication/TestServer MVC + minimal endpoints assert all precedence levels, typed success 200/201/202/204 and error/validation shapes." Prove isolation, cancellation and exception propagation, packed/AOT route.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| Freeze contract and precedence | S1–S3 | Inline | Done | this document |
| Immutable policy, DI and endpoint metadata | S1–S3 | AspNetCore | Candidate | this commit |
| Actual mapped Minimal API and MVC endpoints | S2–S4 | in-process WebApplication endpoint delegates | Candidate; CI pending | this commit |
| Preserve existing packed/AOT path and prove policy | S4 | isolated consumer and existing sample | Candidate; CI pending | this commit |
| Update API surface, docs and changelog | S1–S4 | existing gates | Candidate; CI pending | this commit |

## Log

- L1: "Sí, implementa #341".
- L2: New ResultHttpPolicy copies code/type mappings and matches ordinal code first. Reject invalid/duplicate keys and statuses outside 400–599. No match is explicit absence, not an invalid status. No business failure inference.
- L3: AddResultHttpPolicy registers one immutable global policy; reject repeated global registration. WithResultHttpPolicy attaches native endpoint metadata using ASP.NET Core's most significant (last) entry; no merge across entries. GetResultStatusSelector composes the precedence. Existing direct explicit per-call selectors override policies, and direct parameterless adapters keep the original mapping regardless of registration. WithResultMapping uses contextual mapping on failure without affecting unknown filter values. No additional context overloads on the conversion matrix.
- L4: Explicit production redaction uses existing WithProblemDetailsPolicy after conversion (MVC/direct minimal) or before WithResultMapping (mapped minimal). DI status registration alone neither redacts nor exposes state. Structured validation selector retains the fixed 400 shape. OpenAPI stays explicit.
- L5: No new TestServer dependency; real built WebApplication endpoints run their request delegates with in-process contexts, and MVC uses real discovered controller endpoints, action invoker, scoped services, status/body/Location. This proves wire response construction, not network transport. Existing AOT fixture invokes compiled filter through actual metadata and DI; not a claim of native MVC or HTTP serialization. The only AOT fixture change is a test-only existing framework/package reference and preserving that reference in the packed matrix.
- L6: Exact baseline 2d8a53d59722f5942c0f91a204bcb32848885c44. The attached environment is read-only and has no dotnet executable. Build/test, API snapshot, snippet/skill, package consumer and native AOT gates remain pending on existing CI; never claim verification from source review alone. No release or workflow changes.

- L7: Independent source review found no production/API blocker, but requested all four contextual typed success shapes through both built hosts, actual minimal Location, final mapped client status from a server error category, and MVC status/body/code agreement. The V2 correction changes tests only (plus this ODD log); V1 `ba1453f3b8f815686cd2c742b2ff1cee1a101cfe` remains historical. V2 CI is required.

- L8: V2 AOT Windows and Linux restore failed with NU1510 (warning-as-error): the ASP.NET Core framework already provides DI, but replacing the original sample's explicit DI package would alter its original proof graph. Restore the original AotSmoke source and project byte-for-byte, and retain the original trimmed/native cases with their original explicit DI and package graph. Add a separate actual native packed consumer case (fixture ResulTus.AspNetCore.NativeAot), restoring only the candidate AspNetCore direct package plus its real Validation/Core transitive closure and the framework-provided DI. The existing packed tool verifies local exact bytes and dependency edges before and after the trimmed NativeAOT publish, and executes the binary. This new proof covers compiled filter, metadata and DI, not an actual native MVC/HTTP serializer. Old 25 isolated ordinary consumers and all prior AOT assertions remain unchanged. V3 exact CI required.

- L9: V2 build-and-test and packed build failed CS0108 in all four TFMs because the test controller action named Empty hides ControllerBase.Empty. Rename only that test action to NoContentItem; the HTTP route and all assertions remain unchanged. V3 superseded by this compile correction; exact V4 CI required.
