# ResulTus.Mapper.SourceGenerators — incremental mapper generator

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Mapper.SourceGenerators?label=nuget)](https://www.nuget.org/packages/ResulTus.Mapper.SourceGenerators)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Mapper.SourceGenerators?label=downloads)](https://www.nuget.org/packages/ResulTus.Mapper.SourceGenerators)

`ResulTus.Mapper.SourceGenerators` is the Roslyn incremental generator that implements the
`partial` mapping methods declared on classes marked with `[Mapper]` from
[`ResulTus.Mapper`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mapper/README.md).
It emits plain C# with no runtime reflection and reports `RESULTMAP001`–`RESULTMAP009` diagnostics.

## Install

```bash
dotnet add package ResulTus.Mapper
dotnet add package ResulTus.Mapper.SourceGenerators
```

The generator package contains no runtime assembly: it is packed as an analyzer under
`analyzers/dotnet/roslyn5.12/cs/`. In a repository that compiles from source, reference it with
`OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`.

## Existing destination updates

Declare a two-parameter instance partial method returning `void`, for example
`public partial void Update(Source input, Target target);`. The generator emits direct
assignments to public mutable fields and public non-init setters on a class instance.
Both reference roots must be non-null. Existing ignores and conditions leave the destination
value intact. A null source member is assigned only to a nullable target, or skipped
with the update-only `[MapSkipNull]` method attribute. No constructor is selected for
the root. Nested members use existing conversions and are not merged; updates are not atomic.

## Structural query projections

Declare `public partial Expression<Func<Source, Target>> Projection();` (with the
`System.Linq.Expressions` and `System` namespaces in scope) and pass its result to
`IQueryable<Source>.Select`. The generator emits a structural lambda, not a call to a
mapper or compiled delegate. Constructor and member initialization, scalar identity/implicit
built-in conversions, explicit paths, convention flattening, ignores, boolean conditions and
acyclic conventional nested reference DTO construction are supported. Nullable nested child or
intermediate paths and false conditions produce the destination's
default value; reference root inputs must be non-null. Source getters in null guards
may be evaluated more than once.

Nested child DTO constructors and initializers are inlined without helpers. Nested child members
follow convention; source getters must be pure. Applicable custom converters, cyclic object pairs
(including expanding generic definitions), collection/union/struct object targets and other
unsupported conversions diagnose `RESULTMAP008`. Projection is independent
of creation and update mapping. No query-provider-specific translation is promised.
For trimming/Native AOT construction, prefer constructor-only DTOs: property initializers may
emit BCL Expression.Bind (IL2026), which is not supported in the tested trim path.
See the [Mapper guide](https://github.com/sergteje/ResulTus/blob/main/docs/mapper.md#query-projections).

## Fallible creation mappings

The `[MapFallible]` method attribute opts into mapping a non-nullable object source to `Result<TTarget>` or `Result<TTarget, TError>`. A compatible `[MapConverter]` returns the same Result tier and error type. Constructor parameters are evaluated in declaration order, then writable members in ordinal member order; each conversion executes once, and the first failure returns before the destination is constructed. Converter exceptions and cancellation propagate. The mapper supports an accessible parameterless or by-value mappable constructor, direct members, non-nullable flattened paths, explicit `[MapProperty]`, source/target exclusions and strict root source coverage. Nullable leaves can be consumed by matching nullable converters; a null sent to a non-nullable fallible converter or returned for a non-nullable target is a programming exception. Nullable intermediate paths, conditional assignments, updates and implicit nested-object/collection conversions are not supported in this opt-in and receive generator diagnostics. Existing creation and update methods retain their original semantics.

## Compiler compatibility

Compiler compatibility is separate from application runtime compatibility. This package is built
against Roslyn 5.12.0 and ships `analyzers/dotnet/roslyn5.12/cs/` assets. Use the .NET 11 SDK
(`11.0.x`, Roslyn 5.12 or later) for a supported build, even if your project targets .NET 8–10.
Stock .NET 8, 9 and 10 SDK compilers are not supported for these assets: the compiler may skip
them, resulting in missing source or diagnostics. A custom compiler or Visual Studio configuration
is outside the verified SDK matrix. See the [compiler compatibility guide](https://github.com/sergteje/ResulTus/blob/main/docs/compiler-compatibility.md).

## Usage

```csharp
using ResulTus.Mapper;

public sealed class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class CustomerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

[Mapper]
public partial class CustomerMapper
{
    public partial CustomerDto ToDto(Customer source);
}

var dto = new CustomerMapper().ToDto(new Customer { Id = 1, Name = "Ann" });
```

The generator matches source and target properties by name, flattens nested source properties
(up to four segments) and accepts dotted `[MapProperty]` source paths, maps nested objects,
collections, sets and dictionaries, supports positional record constructors, and produces one
private helper per nested type pair. Recursive pairs preserve source reference identity when a
target can be constructed before its recursive mutable members are mapped. A per-call context
handles cycles and repeated references; non-recursive helper graphs keep the direct path.
`[MapProperty]`, `[MapIgnoreSource]`,
`[MapStrictSource(true)]` and `[MapStrictTarget(true)]` (mapper or method; method overrides mapper; `false` restores legacy behavior),
`[MapIgnoreTarget]`, `[MapCondition]` and `[MapConverter]` configure members; `Option<T>` and
`Either<TLeft, TRight>` from `ResulTus.Union` map structurally when the consumer references the
Union package.

Strict source coverage audits readable root source members on each object mapping (creation, update, projection). Constructor arguments, emitted assignments and emitted conditions account for root usage, including dotted or flattened paths. Explicit source exclusions account for intentionally omitted roots. Target exclusions alone do not account for unused source roots; nested descendants are not audited individually. This opt-in changes diagnostics only, not emitted runtime code.

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `RESULTMAP001` | Error | Unsupported mapper type shape. |
| `RESULTMAP002` | Error | Unsupported mapping method shape. |
| `RESULTMAP003` | Error | Invalid mapping configuration. |
| `RESULTMAP004` | Error | Unsupported member conversion. |
| `RESULTMAP005` | Error | Target construction failure or unmapped target member. |
| `RESULTMAP006` | Error | Invalid or ambiguous converter method. |
| `RESULTMAP007` | Error | Ambiguous flattened source member; map it explicitly with `[MapProperty]` or skip it with `[MapIgnoreTarget]`. |
| `RESULTMAP008` | Error | Unsupported structural projection; use a supported scalar path or acyclic nested reference DTO, ignore the member, or use ordinary creation mapping. |
| `RESULTMAP009` | Error | Opt-in strict source coverage found an unused readable root member; map it or use `[MapIgnoreSource]`. |

A mapper with any diagnostic produces no generated source. The pipeline is incremental: the extracted
model holds rendered text and structural values, so an unchanged mapper is cached when unrelated
compilation changes.

## Limitations

- Generated `[Union]` wrappers can map through one explicit `[MapConverter]` per exact nested source variant and exact destination variant. No variant is inferred by name. A partial mapping method selects this path only when an explicit variant pair exists. Every source variant must have exactly one converter; conflicting whole-wrapper converters, nullable roots, and object configuration are rejected. `[MapFallible]` also accepts branch converters returning the same Result tier and error type; direct branch converters remain valid. Generated named `Match` arguments call only the active conversion, then the destination factory. No mandatory Union dependency is added.
- Unsupported collection or dictionary target types report `RESULTMAP004`; supported collection
  targets are arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`,
  `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` and `IReadOnlySet<T>`,
  and dictionary targets are `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>` and
  `IReadOnlyDictionary<TKey, TValue>`. Collection and dictionary helpers use generated loops with
  capacity from array lengths or collection-interface counts, not arbitrary enumerable properties.
  Array results match the actual enumeration. Converted dictionary-key collisions retain the last
  enumerated value.
- Cycles that re-enter an unfinished constructor or `init`/`required` assignment, or a differently
  configured mapping root, throw `InvalidOperationException`.
- Readable/writable public instance fields map alongside properties; `init`/`required` targets are
  assigned in the initializer, and a nullable reference source with a nullable target returns
  `default` for `null`.
- Enum/string conversions use `ToString()` and `Enum.Parse<TEnum>` (nullable variants included);
  invalid names and non-enum targets keep the existing conversion diagnostics/runtime behavior.
- Measured benchmarks compare generated mapping against Mapster 10.0.16 and hand-written code
  (`docs/performance.md` Mapper section); the generated mapper matches hand-written allocation and
  is 1.3x–2.6x faster than Mapster across the measured shapes. Mapster is a benchmark-only
  reference.

## Related packages

- [`ResulTus.Mapper`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Mapper/README.md)
  — the runtime attributes.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Mapper guide](https://github.com/sergteje/ResulTus/blob/main/docs/mapper.md) — complete mapping
  rules, configuration, Union interop, diagnostics and limits.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
