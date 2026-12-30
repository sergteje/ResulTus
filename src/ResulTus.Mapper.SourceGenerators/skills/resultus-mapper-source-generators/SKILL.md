---
name: resultus-mapper-source-generators
description: "Trigger: ResulTus.Mapper.SourceGenerators, RESULTMAP, generated mapper, partial mapper method. Generate compile-time mappings and fix mapper diagnostics."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when a `[Mapper]` partial method is not generated, when resolving `RESULTMAP001`-`RESULTMAP009`, or when checking generator-supported mapping shapes.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- Reference `ResulTus.Mapper` for attributes and `ResulTus.Mapper.SourceGenerators` for implementation; the generator emits plain C# with no runtime reflection.
- The mapper type must be `partial class` with `[Mapper]`; mapping methods must be `partial` with supported signatures.
- Property mapping maps public readable source members to writable target properties/constructor parameters, including fields and init/required targets.
- Collections and dictionaries support only the documented collection/dictionary interfaces and concrete types; unsupported shapes report `RESULTMAP004`.
- `[MapStrictSource(true)]` checks consumed root source members during object creation, update and projection. Method overrides mapper; explicit source exclusions count, and nested descendants are not checked individually.
- Convention flattening supports up to four nested source segments; ambiguous flattening reports `RESULTMAP007` and requires `[MapProperty]` or `[MapIgnoreTarget]`.
- `Option<T>`/`Either<TLeft,TRight>` map structurally only when `ResulTus.Union` is referenced; `[Union]` wrappers support one explicit converter per exact nested source variant to a destination variant, never name inference; use matching Result tier/error type for fallible branches.
- Creation methods return a target; two-parameter void update methods write public mutable members of an existing class instance. Both reference root arguments are guarded; `[MapSkipNull]` omits null source values. Ignore/false-condition leaves existing values intact.

- Projection methods take no parameters and return `Expression<Func<TSource, TTarget>>`. Pass
  the expression to `IQueryable.Select`; do not compile or invoke it inside a query. Support is
  limited to structural scalar paths, target construction, flattening, ignores, conditions and
  acyclic nested reference DTO construction. Nullable children/intermediates and false conditions
  use the target default. Treat source getters as pure. Do not promise provider-specific translation
  or use custom converters, collection/union/struct object targets or cycles in projections.

- For creation that can fail, opt in with `[MapFallible]` and a matching `Result<TTarget>` or `Result<TTarget,TError>` signature; fallible `[MapConverter]` methods must return the same error tier. Conversions complete before construction; nullable intermediates and conditional/update mapping are not supported by this plan.

## Decision Gates

| Diagnostic | Action |
| --- | --- |
| `RESULTMAP001` | Fix mapper type shape (`partial class`, `[Mapper]`) |
| `RESULTMAP002` | Fix mapping method shape/signature |
| `RESULTMAP003` | Correct invalid mapping attribute configuration |
| `RESULTMAP004` | Use a supported conversion or collection/dictionary target, or add `[MapConverter]` |
| `RESULTMAP005` | Fix target construction or map/ignore every target member |
| `RESULTMAP006` | Fix invalid/ambiguous converter method signature |
| `RESULTMAP007` | Disambiguate flattened source with `[MapProperty]` or skip with `[MapIgnoreTarget]` |
| `RESULTMAP008` | Restrict projection to scalar structural paths or acyclic nested reference DTOs, ignore the member or use conventional creation mapping |
| `RESULTMAP009` | Map the unused root source member or explicitly exclude it with `[MapIgnoreSource]` |

## Execution Steps

1. Add both packages and `using ResulTus.Mapper;`.
2. Declare supported source/target shapes and partial methods.
3. Add `[MapProperty]`, ignore or condition attributes only where convention is insufficient.
4. Build and fix every `RESULTMAP` diagnostic.
5. Verify generated method behavior for null source, flattening, collections and enum conversions.

## Output Contract

Return corrected mapper declarations and mapping calls, citing exact diagnostics and avoiding unsupported runtime reflection alternatives.

## References

No additional local files; this skill is self-contained.
