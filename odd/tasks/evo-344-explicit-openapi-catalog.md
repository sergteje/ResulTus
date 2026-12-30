# EVO-506a2 — Explicit OpenAPI metadata from the error catalog

Owner instruction: "Todo los subagentes a ResulTus máxima prioridad acabar las evoluciones".
Objective: document selected Result error codes using the already implemented #343 catalog
and #341 contextual policy. One independent PR for #344, no package release or version change.

## Specs

- S1 — #344: "Provide opt-in endpoint helper that consumes explicitly selected catalog metadata and policy mapping to describe documented error status/code/schema." Project explicit code/type pairs, do not manufacture Error objects or inspect handlers.
- S2 — #344: "deduplicate deterministically, detect conflicting explicit metadata, preserve manual metadata precedence." Repeated selections union; ordinal code identity and sorted response status/code order. Existing native/error status metadata wins; validation stays native.
- S3 — #344: "No raw detail/templates/instance fields in public OpenAPI by default; safe descriptions only." Metadata includes only status and known codes; no enum restriction, examples or inferred completeness. Request-specific per-call mapping needs manual metadata.
- S4 — #344: "Real minimal WebApplication produces OpenAPI document for endpoints with success/validation/multiple error statuses matching actual responses." Actual in-process mapped request delegates and serialized document; no socket, server start or external request.
- S5 — #344: "Existing Result endpoint metadata unchanged; consumer without OpenAPI dependency compiles; packed integration/AOT where supported." Additive framework-only product, all four supported TFMs, normal and native packed proof.

## Decisions and evidence

- D1 — Baseline `98565e6d22a7c6603c166ec31fd981f9f1239078` (#341). API frozen: `ProducesResultErrors(RouteHandlerBuilder, IEnumerable<(string Code, ErrorType Type)>)`, plus immutable read-only `ResultErrorResponseMetadata`. Shared internal resolver uses exactly endpoint > application > default; code > type within each, no request-specific selection inference. Existing direct converter/defaults and ordinary response metadata behavior remain intact.
- D2 — Real optional ASP.NET document generator exclusively in existing net10.0 tests: `Microsoft.AspNetCore.OpenApi` 10.0.16 and `Microsoft.OpenApi` 2.13.1. Official NuGet metadata: MIT, former depends only on Microsoft.OpenApi [2.13.0,3.0.0), latter's net8.0 asset has zero dependencies. No product dependency or runtime OpenAPI generator added; no Swagger UI. SourceGenerators project reference only in tests to prove actual generated selection. Owner informed before use.
- D3 — Preliminary official NuGet package pages show no advisory on exact versions. Official vulnerability base/delta not accessible from the metadata web channel; no claim of complete audit. Actual NuGet audit enabled at all/low, warnings remain errors, net10 test verifies resolved exact versions, declared graph, no OpenAPI packages in other TFMs, no product edge and no NU19 audit warnings in assets. Must pass before integration.
- D4 — Optional application operation transformer tested with stock .NET 10 generator, augments only helper-owned responses and does not override an existing extension. `x-result-error-codes` is a string array, not the entire set of possible values. Standard ProblemDetails schema names remain; no templates, raw message/instance values or examples.
- D5 — Ordinary and native packed consumers must execute, verify candidate packages and retain all previously existing cases. Native proof builds actual route metadata with the RequestDelegate overload; does not claim native OpenAPI generation or response serialization. No workflow changes.
- D6 — CI pending; no build/test claims from source inspection. API snapshots, docs, skills, all four TFMs, existing coverage threshold, packed consumers and Native AOT remain required.

- D7 — V1 `07ec45ee0456272fd17038f20ab5118f29eaddc1` run 52708341546: ordinary test failed only on the integer success schema assertion at line 84 (JSON Schema type was an array, not a string). Earlier status and code assertions passed. Actual restoration/audit graph test passed; build zero warnings/errors, AspNetCore 146/146 on net8/9/11 and 147/148 on net10. Packed native used actual ILC and executed, 25/25 ordinary isolated and 7 compiler cases, docs and previous AOT passed. V2 handles the generated schema's string or exact integer/string array representation and requires format int32. The official ASP.NET Core 10 schema mapping documents this union under the default AllowReadingFromString option: https://learn.microsoft.com/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0. No unrelated or nullable type is accepted; no product, dependency, assertions outside this schema representation or workflow changes. Exact V2 CI required.

## Acceptance

| Spec | Candidate evidence | Status |
| --- | --- | --- |
| S1–S3 | Generated factory, contextual selection, native/manual precedence both orders, invalid/cross-call conflicts, frozen input, duplicate grouping | CI pending |
| S4 | Actual serialized ASP.NET OpenAPI document, status/code comparison, structured validation, safe extensions, runtime dynamic code and manual response/extension | CI pending |
| S5 | Conditional test dependency graph/audit, all TFM tests, isolated package without generator, native route metadata | CI pending |
