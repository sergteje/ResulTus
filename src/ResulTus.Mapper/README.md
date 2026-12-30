# ResulTus.Mapper — compile-time mapping attributes

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Mapper?label=nuget)](https://www.nuget.org/packages/ResulTus.Mapper)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Mapper?label=downloads)](https://www.nuget.org/packages/ResulTus.Mapper)

`ResulTus.Mapper` carries the declarative attributes for compile-time mapping. Pair it with
[`ResulTus.Mapper.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mapper.SourceGenerators/README.md),
which implements the declared `partial` mapping methods at build time with no reflection at runtime.

## Install

```bash
dotnet add package ResulTus.Mapper
dotnet add package ResulTus.Mapper.SourceGenerators
```

## Usage

```csharp
using ResulTus.Mapper;

public sealed class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Secret { get; set; } = "";
}

public sealed class UserDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Secret { get; set; }
}

[Mapper]
public partial class UserMapper
{
    [MapProperty("FullName", "Name")]
    [MapIgnoreSource("Secret")]
    public partial UserDto ToDto(User source);
}

var dto = new UserMapper().ToDto(new User { Id = 1, FullName = "Ann", Secret = "hidden" });
```

`Secret` stays at its default value because the source member is ignored; mapping methods return
the constructed target directly and throw `ArgumentNullException` for a null top-level reference
source. Nested source properties flatten by convention (`Customer.Address.City` →
`CustomerAddressCity`, up to four segments), and `[MapProperty]` accepts dotted source paths such
as `[MapProperty("Customer.Address.City", "City")]`.

## Attributes

| Attribute | Target | Purpose |
| --- | --- | --- |
| `[Mapper]` | `partial class` | Marks the class whose partial mapping methods the generator implements. |
| `[MapProperty("Source", "Target")]` | mapping method | Overrides the source member or dotted source path for a target property or constructor parameter. |
| `[MapStrictSource(true)]` | mapper class or mapping method | Requires readable root source members to be consumed or explicitly ignored in object mappings; method settings override mapper settings. |
| `[MapStrictTarget(true)]` | mapper class or mapping method | Requires explicit target exclusion when a source exclusion leaves a writable target unmapped; method settings override mapper settings. |
| `[MapIgnoreSource("Member")]` | mapping method | Excludes a source property from convention matching. |
| `[MapIgnoreTarget("Member")]` | mapping method | Skips a writable target property without requiring a source member. |
| `[MapSkipNull]` | update method | Omits null source assignments before conversion. |
| `[MapCondition("Target", "Condition")]` | mapping method | Assigns a target property only when the boolean source condition is true. |
| `[MapConverter]` | helper method | Registers a custom conversion for its parameter→return type pair. |

Strict source coverage checks object creation, update and projection. Constructor, assignment and condition reads consume the root of their source path; nested descendants are not checked individually. An ignored target does not by itself account for an unused source. Use `[MapIgnoreSource]` to exclude it, or `[MapStrictSource(false)]` to disable the mapper's opt-in for one method. `RESULTMAP009` is emitted only under this opt-in.

## Fallible creation mappings

The `[MapFallible]` method attribute opts into mapping a non-nullable object source to `Result<TTarget>` or `Result<TTarget, TError>`. A compatible `[MapConverter]` returns the same Result tier and error type. Constructor parameters are evaluated in declaration order, then writable members in ordinal member order; each conversion executes once, and the first failure returns before the destination is constructed. Converter exceptions and cancellation propagate. The mapper supports an accessible parameterless or by-value mappable constructor, direct members, non-nullable flattened paths, explicit `[MapProperty]`, source/target exclusions and strict root source coverage. Nullable leaves can be consumed by matching nullable converters; a null sent to a non-nullable fallible converter or returned for a non-nullable target is a programming exception. Nullable intermediate paths, conditional assignments, updates and implicit nested-object/collection conversions are not supported in this opt-in and receive generator diagnostics. Existing creation and update methods retain their original semantics.

## Updating an existing destination

Declare `public partial void Update(Source input, Target target);` in a mapper.
The generator assigns eligible public mutable members of the existing class instance without
constructing a new root. Ignored members and false conditions keep their existing values.
A null member is assigned to a nullable target or rejected for a non-nullable target; use
the update-only `[MapSkipNull]` attribute to omit null source members before conversion.
Both root reference arguments must be non-null. Nested and collection members use existing
mapping/conversion semantics, not an implicit merge. Updates are not atomic.

## Query projections

In the same mapper, declare a parameterless
`public partial Expression<Func<Source, Target>> Projection();` method and pass
its result directly to `IQueryable<Source>.Select`. The opt-in generator feature uses existing
rename and ignore attributes, supports scalar flattening, built-in implicit scalar conversions and
inline acyclic nested reference DTO construction, and introduces no runtime attributes or package
dependencies. Nullable child paths and false conditions produce the destination default.
Unsupported conversions, custom converters, recursive pairs, unions and collection targets report
`RESULTMAP008`. The expression contains no compiled delegates or query materialization, and each
query provider decides whether it can evaluate it. See the [projection guide](https://github.com/sergteje/ResulTus/blob/main/docs/mapper.md#query-projections).

## Dependencies and limits

- `ResulTus.Mapper` has no package dependencies; `ResulTus.Mapper.SourceGenerators` carries the
  Roslyn component.
- `Option<T>` and `Either<TLeft, TRight>` mapping works when the consumer references
  `ResulTus.Union`; generated `[Union]` wrappers support exhaustive explicit nested-variant converters in the source generator, without introducing a runtime mapping API.
- Supported collections: arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`,
  `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` and `IReadOnlySet<T>`;
  dictionary targets are `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>` and
  `IReadOnlyDictionary<TKey, TValue>`. Array mappings follow the actual enumeration; converted
  dictionary-key collisions retain the last enumerated value.
- Recursive generated object mappings preserve reference identity for constructible cyclic targets.
  A cycle through an unfinished constructor, `init`/`required` assignment or differently configured
  root fails with `InvalidOperationException`. Non-recursive mappings do not track graphs.
- Readable/writable public instance fields map alongside properties, including `init`/`required`
  targets; a nullable reference source maps to `null` when the target is nullable.
- Enums map to strings with `ToString()` and strings to enums with `Enum.Parse<TEnum>`; nullable
  strings map `null` to `default` and invalid names throw.
- Convention flattening composes up to four nested source property names and accesses nullable
  intermediates with `?.`; ambiguous flattened names report `RESULTMAP007`.
- Measured benchmarks compare generated mapping against Mapster 10.0.16 and hand-written code
  (`docs/performance.md` Mapper section); the generated mapper matches hand-written allocation and
  is 1.3x–2.6x faster than Mapster across the measured shapes. Mapster is a benchmark-only
  reference.

## Related packages

- [`ResulTus.Mapper.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mapper.SourceGenerators/README.md)
  — the incremental generator and `RESULTMAP` diagnostics.
- [`ResulTus.Union`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union/README.md)
  — `Option<T>` and `Either<TLeft, TRight>` mapped structurally.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Mapper guide](https://github.com/sergteje/ResulTus/blob/main/docs/mapper.md) — convention mapping,
  nested objects, collections, configuration, conditions, converters, Union interop, diagnostics and
  limits.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
