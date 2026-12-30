---
name: resultus-mapper
description: "Trigger: ResulTus.Mapper, [Mapper], MapProperty, MapStrictSource, MapIgnoreSource, MapCondition, MapConverter. Define compile-time object mappings without reflection."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when declaring or consuming compile-time mapping between source and target types with `ResulTus.Mapper` attributes and the generated partial mapper implementation.

## Hard Rules

- Reference both `ResulTus.Mapper` and `ResulTus.Mapper.SourceGenerators`; mapping is generated as plain C# with no runtime reflection.
- Mark the mapper `partial class` with `[Mapper]` and declare `partial` mapping methods; the generator implements them directly.
- Convention maps matching public readable source members to writable target properties/constructor parameters, including public fields and init/required targets.
- Nested source properties flatten by convention up to four segments (`Customer.Address.City` -> `CustomerAddressCity`); use `[MapProperty("Customer.Address.City", "City")]` for explicit paths or to resolve `RESULTMAP007` ambiguity.
- `[MapStrictSource(true)]` opts into readable root source coverage for creation, update and projection; a method attribute overrides its mapper. Constructor, assignment and condition reads consume roots; add explicit source exclusions for otherwise-unused roots (target ignores alone do not count).
- Use `[MapIgnoreSource("Member")]` to exclude a source property and `[MapIgnoreTarget("Member")]` to skip a writable target property.
- Use `[MapCondition("Target", "Condition")]` to assign conditionally from a boolean source condition; `[MapConverter]` registers a custom converter for its parameter/return type pair.
- Creation methods return the constructed target directly; updates return void and take source and an existing non-null class destination by value. Update writes only public mutable members; ignore/false-condition preserves values; `[MapSkipNull]` omits null source assignments. Both update root reference arguments are guarded with `ArgumentNullException`.
- Supported collection targets: arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>`, `IReadOnlySet<T>`; dictionary targets: `Dictionary<TKey,TValue>`, `IDictionary<TKey,TValue>`, `IReadOnlyDictionary<TKey,TValue>`.
- Enums map to strings via `ToString()` and strings to enums via `Enum.Parse<TEnum>`; nullable strings map `null` to `default` and invalid names throw.
- `Option<T>`/`Either<TLeft,TRight>` map structurally when `ResulTus.Union` is referenced; generated `[Union]` wrappers can use one explicit converter per exact nested source variant to a destination variant.

- A parameterless `Expression<Func<TSource, TTarget>>` projection method is opt-in. Pass the
  generated expression to `IQueryable.Select`. Only structural scalar paths, flattening,
  ignores, conditions and acyclic nested reference DTO construction are supported. Nullable children
  and false conditions use destination defaults; provider translation is not guaranteed.

- For creation that can fail, opt in with `[MapFallible]` and a matching `Result<TTarget>` or `Result<TTarget,TError>` signature; fallible `[MapConverter]` methods must return the same error tier. Conversions complete before construction; nullable intermediates and conditional/update mapping are not supported by this plan.

## Decision Gates

| Situation | Attribute/action |
| --- | --- |
| Rename or nest source | `[MapProperty("src", "Target")]` |
| Unwanted source member | `[MapIgnoreSource("Name")]` |
| Target without matching source | `[MapIgnoreTarget("Name")]` |
| Conditional assignment | `[MapCondition("Target", "IsEnabled")]` |
| Custom type pair conversion | `[MapConverter]` helper method |
| Flattening ambiguity `RESULTMAP007` | Explicit `[MapProperty]` or skip target |
| Unsupported projection `RESULTMAP008` | Use scalar structural paths, acyclic nested reference DTO construction or conventional creation mapping |
| Strict source omission `RESULTMAP009` | Map the root or exclude it with `[MapIgnoreSource]` |

## Execution Steps

1. Declare source/target types and a `partial class` mapper with `[Mapper]`.
2. Declare `partial` mapping methods for each direction/shape and add only exceptions/overrides needed.
3. Build and resolve `RESULTMAP001`-`RESULTMAP009` diagnostics.
4. Construct the mapper (or resolve it via DI if it has dependencies) and call the partial method.
5. Verify null-source guard, nested paths, collection/dictionary shapes and enum conversions in tests.

## Output Contract

Return mapper declarations and call code that relies on convention where clear, uses explicit attributes for ambiguity, and keeps mapping reflection-free.

## References

No additional local files; this skill is self-contained.
