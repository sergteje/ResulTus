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
Higher arities and the general generator are scoped after the two-alternative slice is measured.

**S5 - Source generator `[Union]`.** A `partial record`/`partial class` marked `[Union]` with
nested `partial` variants generates a closed discriminated union: factories/constructors, exhaustive
`Match`, equality/hashing, safe access and compile-time diagnostics for invalid shapes; no
reflection at runtime; generated code deterministic and incremental.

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
| T1 | S1, S2, S3, S4 | inline | pending | |
| T2 | S5, S6 | inline | pending | |
| T3 | S7, S8 | inline | pending | |
| T4 | S9, S10 | inline | pending | |

## Log

**L1 - Owner request (2026-12-21).** "Luego lo intentamos, seguimos" — continue the ecosystem roadmap
from the execution plan, whose first package phase is `ResulTus.Union` after the independent SemVer
slice.
