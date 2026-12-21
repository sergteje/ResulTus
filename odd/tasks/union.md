# ResulTus.Union

**Objective.** First phase of the ecosystem roadmap (`ECOSYSTEM.md`): a node-free functional
module with `Option<T>`, `Either<TLeft, TRight>`, `Union<T1, T2>` and a source generator for
attributed discriminated unions, without reflection at runtime and with AOT/trimming in mind.
**Branch.** `feat/union`
**Delivery.** New package with independent SemVer (`0.1.0` initial, baseline empty until first
release), its own `CHANGELOG.md`, tests, API snapshot, docs and gates; push/PR and release stay
with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Union.Tests/ResulTus.Union.Tests.csproj -c Release`).

## Specs

**S1 - Package and dependencies.** `src/ResulTus.Union` multi-targets
`net8.0;net9.0;net10.0;net11.0`, has its own `README.md`, `CHANGELOG.md`, `<Version>` and
`<PackageValidationBaselineVersion>` (empty until the first release), references only
`ResulTus` core for interoperability helpers; `Option<T>` and `Either<TLeft,TRight>` do not require
a `Result` value to be constructed or consumed.

**S2 - Option<T>.** `readonly record struct Option<T>` with `Some(T)`/`None` (default is `None`),
`IsSome`/`IsNone`, `Match`, `TryGetValue`, `GetValueOrDefault`, `GetValueOr`, `Map`, `Bind`,
`Filter`, value equality and hashing; no naked `Value` property; no heap allocation for value types
and reference types on both states; `None` is a first-class singleton state.

**S3 - Either<TLeft, TRight>.** `readonly record struct Either<TLeft, TRight>` with `Left`/`Right`
factories, `IsLeft`/`IsRight`, `Match`, `Map`, `MapLeft`, `Bind`, value equality and hashing;
value-type and reference-type payloads avoid boxing; conversions to/from `Option`.

**S4 - Union<T1, T2>.** Runtime two-alternative union with `Match`, `IsFirst`/`IsSecond`,
`TryGetFirst`/`TryGetSecond`, equality and hashing, built without boxing the selected value.
Higher arities stay out of this slice; the attributed generator is included in the phase (L2).

**S5 - Source generator `[Union]`.** A `partial record`/`partial class` marked `[Union]` with
nested variants generates a closed discriminated union: factories and implicit conversions,
exhaustive `Match`, equality/hashing, safe access (`IsX`/`TryGetX`) and compile-time diagnostics for
invalid shapes; no reflection at runtime; generated code deterministic and incremental. The
attribute is `ResulTus.Union.UnionAttribute`; the docs explain .NET 11 native `union`.

**S6 - Result interoperability.** Optional conversions/helpers between `Option<T>`/`Either<TLeft,
TRight>` and `Result`/`Result<T>` live in `ResulTus.Union` without forcing `Result` into the
standalone Option/Either APIs; cancellation and error semantics stay consistent with ResulTus.

**S7 - Serialization.** `System.Text.Json` converters for Option/Either/Union follow the fixed
wire style of `ResulTus.Serialization` (no numeric coercion, deterministic shape), or are
explicitly deferred with a documented follow-up if not in the first slice.

**S8 - Integration gates.** Solution entry, `tests/ResulTus.Union.Tests`, API snapshot
`ResulTus.Union.txt` + `ApiSnapshot` tool mapping, coverage gate entry (≥90%), DocFX scope
(shipped library; generator excluded if separate), `SnippetGate` docs/empties, root README tables
EN/ES parity, and AOT/trimmed smoke when the package has runtime behavior.

**S9 - Documentation.** `docs/union.md` guide (install, Option, Either, Union, generator,
interoperability, constraints) with compiled fences, package READMEs, and CHANGELOG `[0.1.0]`.

**S10 - Verification.** Tests cover each rule through public behaviour: states, nullability,
equality/hash, boxing/allocation probes, cancellation-free sync paths, generator diagnostics and
generated text without reflection tokens; full Release build/tests, SnippetGate, DocFX, coverage
gate and AOT smoke stay green.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3, S4 | inline | done | 974836f |
| T2 | S5, S6 | inline | done | 974836f |
| T3 | S7, S8 | inline | done | 974836f |
| T4 | S9, S10 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-21).** "Luego lo intentamos, seguimos" — continue the ecosystem roadmap
from the execution plan, whose first package phase is `ResulTus.Union` after the independent SemVer
slice.

**L2 - Owner scope decision (2026-12-21).** "Los union types son propios de net 11"; "Venga todo lo
del paquete union". The full package slice stays (Option/Either/Union runtime, `[Union]` generator,
Result interop, JSON, gates), but `ResulTus.Union` does not mirror the Result satellite packages
(HTTP, ProblemDetails, Validation); convert to Result at the boundary. Native `union` in .NET 11 is
documented and the `[Union]` attribute lives in `ResulTus.Union`.

**L3 - Verification evidence (2026-12-21).** Release build 0 warnings/0 errors; full solution test
green with `ResulTus.Union.Tests` 79/79 on net8/9/10/11; ApiCompat 13/13; Union coverage 97.9% lines
(gate >=90%); SnippetGate 30 docs/166 blocks; DocFX 0 warnings/0 errors; `dotnet pack` produced
`ResulTus.Union.0.1.0` nupkg/snupkg and `ResulTus.Union.SourceGenerators.0.1.0` nupkg; AotSmoke
trimmed publish and run passed; local Native AOT publish reached the link step and failed on the
host's missing `advapi32.lib`, which the `windows-latest` CI job covers.
