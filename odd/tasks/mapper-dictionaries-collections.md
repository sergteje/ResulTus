# ResulTus.Mapper dictionaries and richer collections

**Objective.** Extend `ResulTus.Mapper.SourceGenerators` with dictionary mapping
(`Dictionary`/`IDictionary`/`IReadOnlyDictionary`) and set targets (`HashSet`/`ISet`/
`IReadOnlySet`), and replace LINQ/delegate-based collection generation with generated loop helpers
that preserve order, capacities and null semantics without reflection.
**Branch.** `feat/mapper-dictionaries-collections` (stacked on `feat/mapper-flattening-paths`)
**Delivery.** Additive API/behavior on the Mapper packages; independent SemVer release remains
owner-approved. No new dependency or package.
**Test runner.** `dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`.

## Specs

**S1 - Compatibility and zero reflection.** Existing mappings and diagnostics stay unchanged
except the previously unsupported `HashSet<T>` target, which is now supported. Generated
collection/dictionary helpers contain no reflection, `Activator`, `typeof`, delegates or
`System.Linq`/`Enumerable` calls.

**S2 - Optimized collection helpers.** Arrays, `List<T>`, `IList<T>`, `ICollection<T>`,
`IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` and
`IReadOnlySet<T>` targets map from single-rank arrays or `IEnumerable<T>` sources (excluding
strings and dictionaries). Generated helpers allocate the concrete target once, pre-size when the
source has an accessible `Length`/`Count`, iterate with `foreach`/loops and convert elements with
the existing conversion pipeline. Nullable source and target collections preserve the existing
null-to-null rule; nullable source to non-nullable target keeps the existing non-guarded behavior.
Array targets with known count fill an array directly; otherwise a `List<T>` buffer is used and
converted with `ToArray()`. Set targets return a `HashSet<T>` assignable to the declared target.

**S3 - Dictionary mapping.** `Dictionary<TKey,TValue>`, `IDictionary<TKey,TValue>` and
`IReadOnlyDictionary<TKey,TValue>` targets map from dictionary sources (`Dictionary`, the two
interfaces, or any `IEnumerable<KeyValuePair<TKey,TValue>>`) or a `KeyValuePair` sequence.
Keys and values convert through the existing conversion pipeline (implicit conversion, converters,
nested object helpers, collections); the helper produces a new `Dictionary` assigning by key in
source enumeration order. Nullable dictionary source/target preserves null-to-null. A dictionary
target with a non-dictionary source reports `RESULTMAP004`; unsupported dictionary target shapes
also report `RESULTMAP004`.

**S4 - Verification.** Tests cover array/list/set targets from arrays, lists and `IEnumerable`
sources, null collection handling, set interfaces (`ISet`, `IReadOnlySet`), dictionary mapping
with nullable/nested values and read-only interfaces, `IEnumerable<KeyValuePair>` source and
`KeyValuePair` element mapping, nullable dictionary null-to-null, `RESULTMAP004` for non-dictionary
source to dictionary target, generated text containing loops and no `System.Linq`/reflection, and
existing tests staying green. Release build, full solution tests, ApiCompat snapshots, SnippetGate
and DocFX stay green.

**S5 - Documentation.** `docs/mapper.md`, both package READMEs and changelogs document dictionary
and set support and the loop-based generation; root `CHANGELOG.md` records the additive change.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | pending | |
| T2 | S4 | inline | pending | |
| T3 | S4, S5 | inline | pending | |

## Log

**L1 - Owner request (2026-12-23).** "Sigue" — continue the Mapper plan with M1.2 dictionaries and
collections, keeping generated code reflection-free and optimized (no LINQ for collection loops).
