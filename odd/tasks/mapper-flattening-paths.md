# ResulTus.Mapper flattening and source member paths

**Objective.** Extend `ResulTus.Mapper.SourceGenerators` so convention mapping can flatten nested
source properties (`Customer.Address.City` → `CustomerAddressCity`) and `[MapProperty]` accepts
dotted source paths (`[MapProperty("Customer.Address.City", "City")]`). The generated code stays
plain C# with zero reflection, evaluates each path member once, and is null-safe across nullable
intermediates.
**Branch.** `feat/mapper-flattening-paths`
**Delivery.** Additive behavior on `ResulTus.Mapper` and `ResulTus.Mapper.SourceGenerators`
(independent SemVer; release preparation keeps `<Version>`/baseline handling for the owner). No new
dependency or package; push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and zero reflection.** `ResulTus.Mapper` and
`ResulTus.Mapper.SourceGenerators` keep their target frameworks, dependencies and existing mapping
rules. Existing exact-name mappings, explicit `[MapProperty]` simple names, constructors, records,
structs, nested object helpers and all existing `RESULTMAP001`–`RESULTMAP006` diagnostics keep
their behavior. Generated flattening code contains no reflection, `Activator`, `typeof`, dynamic
invocation or runtime discovery, and no LINQ for path access.

**S2 - Convention flattening.** For a writable target property or constructor parameter with no
exact-name source property and no explicit `[MapProperty]` override, the generator resolves a
unique source property path of up to four segments whose concatenated property names equal the
target member name using ordinal comparison (for example `Customer.Name` → `CustomerName` and
`Customer.Address.City` → `CustomerAddressCity`). Exact-name source properties win over flattened
paths. `[MapIgnoreSource("Customer")]` excludes every flattened path whose first segment is
`Customer`. Traversal includes inherited and interface properties, follows nullable value and
reference intermediates, stops when a type already expanded on the current path would repeat, and
does not descend into scalars, enums, collections, `Option` or `Either`. When two or more distinct
paths flatten to the same target name, convention resolution fails and reports a new
`RESULTMAP007` error naming the target member, the source type and the candidate paths; an explicit
`[MapProperty]` with a dotted path resolves the ambiguity.

**S3 - Explicit source paths.** `[MapProperty("A.B.C", "Target")]` resolves a dotted source path
segment by segment through readable source properties (including nullable intermediates) for both
target properties and constructor parameters. A missing segment reports `RESULTMAP003`; a path
whose first segment is excluded by `[MapIgnoreSource]` reports `RESULTMAP003`. Explicit paths
override convention flattening and may resolve an otherwise ambiguous flattened name.

**S4 - Null-safe generation and conversion.** When any segment before the leaf is nullable
(`Nullable<T>` or nullable reference), the generated expression uses null-conditional access
(`?.`) so a null intermediate never throws. A nullable leaf reference maps through the existing
reference-nullability rules; a value or enum leaf behind a nullable intermediate evaluates the path
once with a pattern (`is T value`) and maps `default` of the target when the chain is null,
otherwise converting the extracted value to the target (nullable or not). Leaf values are never
read twice for the same mapping expression.

**S5 - Verification.** Tests cover multi-level convention flattening, exact-name precedence,
constructor parameter flattening, explicit dotted paths for properties and constructor parameters,
nullable reference and value intermediates on both null and present chains, misaligned value/string
targets, cycle termination, `[MapIgnoreSource]` excluding flattened paths, `RESULTMAP007` on
ambiguity and explicit resolution of it, missing/excluded explicit path diagnostics, generated text
asserting null-conditional access and reflection-free output, and the existing suite staying green.
The `ResulTus.Mapper.SourceGenerators` tests, Authoring/Mapper tests, Release build, full solution
tests, ApiCompat snapshot, SnippetGate and DocFX stay green; the mapper packages remain above the
90% coverage gate where measured.

**S6 - Documentation.** `docs/mapper.md`, `src/ResulTus.Mapper/README.md`,
`src/ResulTus.Mapper.SourceGenerators/README.md` and the diagnostics table document flattening,
dotted `[MapProperty]` paths, the four-segment bound and `RESULTMAP007` with compiled snippets;
package changelogs and the root `CHANGELOG.md` record the additive change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4 | inline | done | 56d062b |
| T2 | S5 | inline | done | 56d062b |
| T3 | S5, S6 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "El helper y después el mapper (hay que mejorarlo mucho para no
depender de mapster o peor aún de automapper)" → "Adelante" → "Ojo cero reflexión, y optimizado si
hace falta usar span<T> etc se usa". Start the Mapper improvement plan with M1.1: convention
flattening, dotted `[MapProperty]` source paths and ambiguity diagnostics, keeping generated code
reflection-free and allocation-lean.

**L2 - RED/GREEN and verification evidence (2026-12-23).** Tests were written before the generator
change; run against the base commit in a scratch worktree they failed RED 7/70 (flattening
convention/paths, explicit paths, nullable value intermediates, cycle flattening, ambiguity and
generated null-conditional text), while the new implementation made the focused suite GREEN 70/70
on net8/9/10/11. Release build 0 warnings/0 errors; full solution tests green (exit 0); ApiCompat
snapshots unchanged; `ResulTus.Mapper` module coverage 100% lines (64/64); SnippetGate 42
documents/241 blocks; DocFX 0 warnings/0 errors. Generated flattening uses `?.` for nullable
intermediates and a single `is T value` pattern for value leaves so the path is read once; no
reflection, `Activator`, `GetType`, `typeof` or LINQ appears in the emitted code. `RESULTMAP007` was
added to the generator diagnostics and analyzer release notes; existing `RESULTMAP001`–`006`
behavior and tests stayed unchanged.
