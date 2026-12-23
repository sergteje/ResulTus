# ResulTus.Mapper public fields and nullable top-level source

**Objective.** Extend `ResulTus.Mapper.SourceGenerators` so readable/writable public instance fields
participate in convention mapping, flattening, explicit paths, conditions and target construction
alongside properties (including `init` and `required` members), and allow a nullable reference
source parameter to map to a nullable target with `null` propagation while non-nullable targets
keep `ArgumentNullException`.
**Branch.** `feat/mapper-fields-nullable-source` (stacked on the Mapper slices)
**Delivery.** Additive behavior on the Mapper packages; release remains owner-approved. No new
dependency or package; generated code stays reflection-free with no LINQ for member access.
**Test runner.** `dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`.

## Specs

**S1 - Public fields.** Readable instance fields (non-static, non-const, accessible) are source
members for convention mapping, flattening, explicit dotted `[MapProperty]` paths and `[MapCondition]`
conditions. Writable instance fields (non-static, non-const, non-readonly, accessible) are target
members assigned in the object initializer and subject to `[MapProperty]`/`[MapIgnoreTarget]`/
unmapped diagnostics. Inherited fields are included; implicit compiler fields and inaccessible
members are ignored; properties keep precedence when names collide.

**S2 - `init` and `required` targets.** Target `init`-only properties and `required` members are
writable targets; generated object initializers assign every mapped `required` member so the
consumer compilation has no `CS9035`/required-member errors. Unmapped writable target members
still report `RESULTMAP005`.

**S3 - Nullable top-level source.** A mapping method with a nullable reference source parameter
(`Source?`) and a nullable target (annotated reference `Target?` or `Nullable<T>` return) emits a
null check returning `default` and maps non-null sources unchanged. A nullable source with a
non-nullable target keeps `ArgumentNullException.ThrowIfNull`. Top-level `Nullable<T>` value
sources remain `RESULTMAP002`.

**S4 - Verification.** Tests cover source/target fields, inherited fields, fields in flattening,
explicit paths and conditions, `init`-only and `required` targets compiling and mapping, nullable
source to nullable target returning null and mapping non-null input, nullable source to
non-nullable target throwing, `Nullable<T>` source diagnostic, generated text staying
reflection-free/loop-based, and existing tests staying green. Release build, full solution tests,
ApiCompat snapshots, SnippetGate and DocFX stay green.

**S5 - Documentation.** `docs/mapper.md`, both package READMEs and changelogs document field
mapping and nullable-source behavior; root `CHANGELOG.md` records the additive change.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | done | e799e75 |
| T2 | S4 | inline | done | e799e75 |
| T3 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "Siguiente" — continue the Mapper plan with M1.3: public
fields, `init`/`required` targets and nullable top-level source handling.

**L2 - RED/GREEN and verification evidence (2026-12-23).** Test-first: the new field/init/required
and nullable-source tests failed RED 3/78 before the implementation; the implementation made the
focused suite GREEN 78/78 on net8/9/10/11. Release build 0 warnings/0 errors; full solution tests
green (exit 0); SnippetGate 42 documents/241 blocks; DocFX 0 warnings/0 errors; ApiCompat snapshots
unchanged. Public fields flow through the same `MappableMember` abstraction as properties, so
flattening, dotted paths and conditions cover them without a parallel code path; a nullable
reference source with nullable target emits `if (source is null) return default(Target?)` while a
non-nullable target keeps `ArgumentNullException.ThrowIfNull`, and `Nullable<T>` sources remain
`RESULTMAP002`.
