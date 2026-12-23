# ResulTus.Mapper enum and string conversions

**Objective.** Add built-in `enum` → `string` (`ToString`) and `string` → `enum`
(`Enum.Parse<TEnum>`) conversions, including nullable enum and nullable string variants, so DTO
mapping does not need a manual `[MapConverter]` for the most common enum boundary.
**Branch.** `feat/mapper-enum-string-conversions` (stacked on the Mapper slices)
**Delivery.** Additive behavior on `ResulTus.Mapper.SourceGenerators`; release remains
owner-approved. No new dependency or package; generated code stays reflection-free.
**Test runner.** `dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`.

## Specs

**S1 - Enum to string.** An enum source (including `Nullable<TEnum>`) mapped to `string`
(including `string?`) generates `(<source>).ToString()`; a nullable enum uses `?.ToString()` so
`null` stays `null` for a nullable string target, and non-nullable string targets use the same
null-forgiving shape as other nullable-to-non-nullable conversions. Element conversions inside
collections/dictionaries flow through the same path.

**S2 - String to enum.** A `string` source mapped to an enum target generates
`global::System.Enum.Parse<TEnum>(source)`; a nullable string source guards `null` and returns
`default` of the target (nullable enum or non-nullable default), parsing the non-null value.
Nullable enum targets receive the parsed value wrapped in `Nullable<TEnum>`. Invalid values and
non-enum target shapes keep the existing `RESULTMAP004` diagnostics.

**S3 - Compatibility and zero reflection.** Existing mappings and diagnostics stay unchanged except
enum→string is no longer reported as unsupported; the corresponding diagnostic test is updated to
another unsupported pair. Generated text contains no reflection, `Activator`, `typeof` or LINQ.

**S4 - Verification.** Tests cover enum→string, nullable enum→nullable string and non-nullable
string mapping, string→enum and nullable string→nullable enum/default mapping, enum/string
element conversions in collections, reflection-free generated text, updated `RESULTMAP004` case,
and the existing suite staying green. Release build, full solution tests, ApiCompat snapshots,
SnippetGate and DocFX stay green.

**S5 - Documentation.** `docs/mapper.md`, both package READMEs and changelogs document enum/string
conversions; root `CHANGELOG.md` records the additive change.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | done | 4a4854d |
| T2 | S4 | inline | done | 4a4854d |
| T3 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Adelante" — continue the Mapper plan with M1.4: built-in
`enum ↔ string` conversions including nullable variants.

**L2 - RED/GREEN and verification evidence (2026-12-23).** Test-first: the enum/string tests
failed RED 2/81 before the implementation; the implementation made the focused suite GREEN 81/81 on
net8/9/10/11. Release build 0 warnings/0 errors; full solution tests green (exit 0); SnippetGate 42
documents/241 blocks; DocFX 0 warnings/0 errors; ApiCompat snapshots unchanged. Enum → string uses
`ToString()` (nullable enum `?.ToString()`), string → enum uses generic
`global::System.Enum.Parse<TEnum>` with nullable-string null guards; collection/dictionary element
conversions reuse the same path. The existing enum→string `RESULTMAP004` diagnostic test now pins
enum→`DateTime` instead.
