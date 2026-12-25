# HTTP client audit — structural ProblemDetails and extension decoding

Objective: make ProblemDetails equality/hash coherent and reject invalid Unicode before retaining nested extension values.
Branch: `fix/httpclient-structural-json-171-172`. Delivery: one PR, no version/tag change.
Test runner: `dotnet test tests/ResulTus.HttpClient.Tests/ResulTus.HttpClient.Tests.csproj -c Release`.

## Specs

- **S1** — #171: "Equal values must share hash on all supported TFMs. Cover reordered properties, equivalent numeric forms, nested objects and arrays, HashSet and Dictionary; preserve inequality semantics."
- **S2** — #172: "Detect invalid nested strings before retaining them or represent a controlled decode failure, retaining original HTTP status. Test objects, arrays, nested invalid and valid Unicode. Do not lose existing valid extension support."

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | inline | passed locally; full CI pending | this commit |
| T2 | S2 | inline | passed locally; full CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Comienza creando las issues y pr de ResulTus, cuando hayamos finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y PRs de arquitectura

### L2 — baseline evidence and decisions

The ten focused regressions all failed on the exact audit commit under net11.0 Release:
structurally equal keys produced inconsistent hashes and malformed Unicode within extensions
survived all five response conversion/send paths.

Order object properties by decoded ordinal name with stable ordering for repeated names;
array order is significant. Hash decoded strings and normalized numeric significands with
an exponent modulo 2^32 (ordinary hash collisions are permitted). This is not a lossy equality
comparison; .NET 9+ still uses JsonElement.DeepEquals. The .NET 8 fallback retains its lexical
number comparison but traverses JsonElement directly to handle nested duplicate names without
the JsonNode materialization exception. Traversal has a sufficient-stack guard for direct
caller-provided JsonElements beyond default document depth.

The parser walks extension string values and property names before cloning; the existing
byte budget and JsonDocument depth limit still bound the input. Opaque extension contents
(including valid duplicate nested property names) are preserved.

### L3 — verification

Release, SDK 11.0.100: net8.0 129/129; net9.0, net10.0, net11.0 each 132/132,
zero failed/skipped. Includes hash-key behavior through both the problem and status-error model,
numeric representation and precision cases, and all five nested invalid/valid Unicode routes.
Full CI pending; no numeric benchmarks or publication were performed.
