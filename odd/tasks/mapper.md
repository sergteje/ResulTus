# ResulTus.Mapper

**Objective.** Fifth roadmap phase (`ECOSYSTEM.md` §4.6): compile-time mapping generation with an
independent API, without reflection at runtime and without depending on or replacing Mapperly.
`ResulTus.Mapper` carries the declarative attributes; `ResulTus.Mapper.SourceGenerators` implements
`partial` mapping methods on `[Mapper]` classes for DTO↔entity/model mappings with nested objects,
collections, declarative overrides, conditional members, custom converters and Option/Either interop.
**Branch.** `feat/mapper`
**Delivery.** New runtime attribute package and source generator with independent SemVer (`0.1.0`
initial, baseline empty until first release), README/CHANGELOG each, tests, API snapshot for the
runtime package, docs and gates; push/PR and release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`).

## Specs

**S1 - Packages and dependencies.** `src/ResulTus.Mapper` multi-targets
`net8.0;net9.0;net10.0;net11.0`, contains only the public attributes (no runtime mapping engine and
no third-party dependency), has its own `README.md`, `CHANGELOG.md`, `<Version>0.1.0</Version>` and
an empty `<PackageValidationBaselineVersion>`. `src/ResulTus.Mapper.SourceGenerators` targets
`netstandard2.0`, references `Microsoft.CodeAnalysis.CSharp` as a private asset, packs its assembly
under `analyzers/dotnet/roslyn5.12/cs/`, has its own `README.md`/`CHANGELOG.md`/`<Version>0.1.0</Version>`
with empty baseline and inherits the Roslyn component settings used by the other generators. The
generator references no `ResulTus.*` runtime assembly; it recognizes Union types by metadata name so
Option/Either mapping compiles when the consumer references `ResulTus.Union`.

**S2 - Runtime attributes.** `ResulTus.Mapper` exposes sealed attributes:
`MapperAttribute` (`AttributeTargets.Class`, `Inherited = false`, `AllowMultiple = false`);
`MapPropertyAttribute(string source, string target)`, `MapIgnoreSourceAttribute(string member)`,
`MapIgnoreTargetAttribute(string member)` and `MapConditionAttribute(string target, string condition)`
(all `AttributeTargets.Method`, `Inherited = false`, `AllowMultiple = true`, exposing read-only
`Source`/`Target`/`Member`/`Condition` properties); and `MapConverterAttribute`
(`AttributeTargets.Method`, `Inherited = false`, `AllowMultiple = false`). Attributes only store
their arguments; argument semantics are validated by the generator.

**S3 - Mapping methods and convention generation.** A `[Mapper]` target must be a top-level,
non-static, non-generic, non-record partial class; the generator emits one `partial` class part in
the same namespace implementing every declared mapping method. A mapping method must be an instance,
non-generic, accessible (`public`/`internal`), `partial` definition with one by-value parameter and
a non-void return type; its parameter is the source and its return type the target. Generated code
is reflection-free, deterministic and needs no runtime configuration. Convention mapping:
- Source and target readable instance properties (including inherited and, for interface sources,
  interface properties) are matched by exact ordinal name.
- A target is constructed with an accessible parameterless constructor plus an object initializer,
  or else with an accessible constructor whose every parameter matches a source member (property or
  `MapProperty` target name); properties already filled through the constructor are not set again.
  Struct targets are constructible through their parameterless constructor.
- Writable target properties/constructor parameters without a mapped source member are an error;
  read-only target properties are ignored. A target property whose same-named source property is
  excluded by `MapIgnoreSource` is left at its default value instead of being an error.
- Same type (ignoring nullability) and implicit conversions map directly; nullable reference
  mismatches are suppressed without changing runtime behavior.
- Nested object mappings are emitted as private helper methods keyed by type pair, reused for
  recursion so cyclic object graphs compile; a nullable source nested object maps to `null` when
  the target member is nullable and passes `null!` through otherwise.
- Collection mappings support source arrays and `IEnumerable<T>` implementations (except `string`)
  into target arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`
  and `IReadOnlyCollection<T>`, converting elements recursively; nullable source collections map to
  `null` when the target collection is nullable; unsupported collection directions report a
  diagnostic.
- A top-level reference source throws `ArgumentNullException` when `null`; a top-level
  `Nullable<T>` source parameter is unsupported (diagnostic `RESULTMAP002`).
- Multiple mapping methods may live in one `[Mapper]` class; `ToDto`/`ToEntity` direction pairs are
  independent methods.

**S4 - Declarative configuration and converters.** Applied to a mapping method:
- `[MapProperty("Source", "Target")]` maps a target writable property or selected constructor
  parameter from the named source property, overriding the convention name; multiple attributes are
  allowed; duplicate targets, unknown/inaccessible source or target members, read-only targets, or a
  source ignored by `MapIgnoreSource` report `RESULTMAP003`.
- `[MapIgnoreSource("Member")]` removes a source property from convention matching; a writable
  target property with the same name is skipped and left at its default value (unknown member
  reports `RESULTMAP003`); `[MapIgnoreTarget("Member")]` skips a writable target property without
  requiring a source (unknown member, constructor parameter or duplicate/conflicting target reports
  `RESULTMAP003`).
- `[MapCondition("TargetProperty", "ConditionProperty")]` assigns the target writable property only
  when the named readable `bool` source property is true, otherwise `default(TargetType)`; condition
  targets must be mapped writable properties (not constructor parameters); duplicates, unknown
  members or non-bool/inaccessible conditions report `RESULTMAP003`.
- `[MapConverter]` marks a helper method on the mapper class used for a matching source→target type
  pair (ignoring reference nullability), taking precedence over convention mapping; helper methods
  may be static or instance, must be non-generic methods with one by-value parameter and a non-void
  return type, and duplicates for the same pair report `RESULTMAP006`; invalid converter shapes
  report `RESULTMAP006`.

**S5 - Union interoperability.** Without referencing `ResulTus.Union` at generator time:
- `ResulTus.Union.Option<T>` maps to `Option<U>` preserving `Some`/`None` and mapping the payload
  recursively; `Option<T>` maps to a nullable target type (`T?`-style reference or `Nullable<U>`)
  by converting the `Some` payload and mapping `None` to the default; a nullable source maps to
  `Option<U>` (`null` → `None`, non-null → `Some` converted); a non-nullable non-Option source maps
  to `Option<U>` by wrapping the converted value in `Some`.
- `ResulTus.Union.Either<TLeft, TRight>` maps to `Either<TLeft2, TRight2>` preserving the active
  side and mapping each payload recursively.
- Attributed `[Union]` hierarchies are not structurally mapped in 0.1.0; a `[MapConverter]` or
  manual code covers them (documented limitation).

**S6 - Diagnostics.** `RESULTMAP001` unsupported mapper type shape; `RESULTMAP002` unsupported
mapping method shape; `RESULTMAP003` invalid mapping configuration; `RESULTMAP004` unsupported member
conversion; `RESULTMAP005` target construction or unmapped target member; `RESULTMAP006` invalid or
ambiguous converter method. Every diagnostic is a `DiagnosticSeverity.Error` in category
`ResulTus.Mapper`, reported with a source location, and a mapper with any diagnostic emits no
source.

**S7 - Verification and integration gates.** Tests exercise attributes and generated behavior
through the public API: attribute shapes, generated text/reflection-free/determinism/incremental
caching, default object/record/struct mapping, nested objects and nullability, collections,
configuration attributes, conditional members, custom converters, Option/Either mapping, runtime
execution through emitted assemblies, and diagnostic theories for every code. Solution entries for
runtime, generator and `tests/ResulTus.Mapper.Tests`; API snapshot `ResulTus.Mapper.txt` through
`ApiSnapshot`/ApiCompat (generator excluded from snapshots like the other generators); coverage gate
entry for `ResulTus.Mapper` ≥90%; DocFX scope includes `ResulTus.Mapper`, excludes
`ResulTus.Mapper.SourceGenerators`, and `DocfxSiteConfigTests` is updated; SnippetGate references
`ResulTus.Mapper.SourceGenerators` as an analyzer and compiles guide/README fences; AotSmoke
exercises a generated mapper with nested/collection/Option/conditional mapping under
trimming/Native AOT.

**S8 - Documentation.** `docs/mapper.md` guide (install, `[Mapper]` methods, convention mapping,
nested/collections, declarative configuration, conditions, converters, Union interop, diagnostics
table, AOT/limits) with compiled fences; runtime and generator `README.md`/`CHANGELOG.md` `[0.1.0]`;
root README EN/ES package and guide rows; `ECOSYSTEM.md` status/phase/priority updates. Benchmarks
are documented as a follow-up and no performance claim is made in 0.1.0.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4, S5 | inline | done | 6334470 |
| T2 | S6, S7 | inline | done | 136ae4f |
| T3 | S7, S8 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-22).** "Adelante" — start the next roadmap phase, `ResulTus.Mapper`
(Fase 5), after `ResulTus.Workflow` 0.1.0 was merged and released; follow the ODD
specification-first flow used for Union, Contracts, Resilience and Workflow.

**L2 - RED/GREEN and verification evidence (2026-12-22).** Test-first: the runtime attributes and an
empty generator scaffold compiled and the 59 new tests failed RED on net10.0 (55 failing, 4 attribute
tests passing); the implementation made them GREEN 59/59 on net8/9/10/11. Release build 0
warnings/0 errors; full solution tests green (exit 0); ApiCompat 19/19; `ResulTus.Mapper` coverage
100.00% lines (64/64, gate >=90%); SnippetGate 42 documents/210 blocks (generator attached as
analyzer); DocFX 0 warnings/0 errors; `dotnet pack` produced `ResulTus.Mapper.0.1.0`
nupkg/snupkg and `ResulTus.Mapper.SourceGenerators.0.1.0` nupkg; AotSmoke trimmed publish and run
passed including generated nested/collection/Option/condition mapping. Local Native AOT link
remains blocked by the host's missing `advapi32.lib`; CI covers it. Benchmarks remain a follow-up.
