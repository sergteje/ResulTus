# Mapper

`ResulTus.Mapper` generates reflection-free mapping code at compile time. A `partial` class marked
with `[Mapper]` declares `partial` mapping methods; `ResulTus.Mapper.SourceGenerators` implements
them by matching source and target members, constructing the target, and composing nested objects,
collections, custom converters and `Option`/`Either` values. No reflection is used at runtime and no
external mapper package is required.

The API is independent from Mapperly; adopting this package does not force replacing Mapperly in
existing projects.

## Install

```bash
dotnet add package ResulTus.Mapper
dotnet add package ResulTus.Mapper.SourceGenerators
```

`ResulTus.Mapper` carries the runtime attributes only. `ResulTus.Mapper.SourceGenerators` is a
Roslyn incremental generator packed as an analyzer; the consumer references it as a regular package
(or a project reference with `OutputItemType="Analyzer"` in a multi-project repository).

## Declaring a mapper

A `[Mapper]` type must be a top-level, non-static, non-generic, non-record `partial` class. Each
mapping method is an instance `public` or `internal` `partial` method. Creation methods take
one by-value source parameter and return the constructed target; update methods take a source
and existing target by value and return `void`. Projection methods take no parameters and
return `Expression<Func<TSource, TTarget>>`. Declare one method per direction.

```csharp
using ResulTus.Mapper;

public sealed class OrderEntity
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public decimal Total { get; set; }
    public OrderAddressEntity? ShippingAddress { get; set; }
    public List<OrderLineEntity> Lines { get; set; } = [];
}

public sealed class OrderAddressEntity
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
}

public sealed class OrderLineEntity
{
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
}

public sealed class OrderDto
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public decimal Total { get; set; }
    public OrderAddressDto? ShippingAddress { get; set; }
    public IReadOnlyList<OrderLineDto> Lines { get; set; } = [];
    public string? InternalNote { get; set; }
}

public sealed class OrderAddressDto
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
}

public sealed class OrderLineDto
{
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
}

[Mapper]
public partial class OrderMapper
{
    [MapProperty("Reference", "Number")]
    [MapIgnoreTarget("InternalNote")]
    public partial OrderDto ToDto(OrderEntity source);
}
```

```csharp
using ResulTus.Mapper;

var order = new OrderEntity
{
    Id = 42,
    Reference = "ORD-42",
    Total = 99.5m,
    ShippingAddress = new OrderAddressEntity { Street = "Main 1", City = "Madrid" },
    Lines = [new OrderLineEntity { Sku = "A1", Quantity = 2 }],
};

var dto = new OrderMapper().ToDto(order);
string summary = $"{dto.Number}|{dto.ShippingAddress?.City}|{dto.Lines[0].Sku}";
```

## Fallible creation mappings

The `[MapFallible]` method attribute opts into mapping a non-nullable object source to `Result<TTarget>` or `Result<TTarget, TError>`. A compatible `[MapConverter]` returns the same Result tier and error type. Constructor parameters are evaluated in declaration order, then writable members in ordinal member order; each conversion executes once, and the first failure returns before the destination is constructed. Converter exceptions and cancellation propagate. The mapper supports an accessible parameterless or by-value mappable constructor, direct members, non-nullable flattened paths, explicit `[MapProperty]`, source/target exclusions and strict root source coverage. Nullable leaves can be consumed by matching nullable converters; a null sent to a non-nullable fallible converter or returned for a non-nullable target is a programming exception. Nullable intermediate paths, conditional assignments, updates and implicit nested-object/collection conversions are not supported in this opt-in and receive generator diagnostics. Existing creation and update methods retain their original semantics.

## Updating an existing object

Declare a second partial method of the shape `void Update(Source input, Target target)`.
The existing target must be a non-null class instance; a null reference source is rejected as well.
The generator does not select or call a root constructor. Only public mutable instance fields
and public properties with a public non-init setter are eligible for writes.

```text
[Mapper]
public partial class CustomerMapper
{
    [MapIgnoreTarget("Id")]
    [MapCondition("Email", "IncludeEmail")]
    public partial void Update(CustomerDto input, Customer target);

    [MapSkipNull]
    [MapIgnoreTarget("Id")]
    public partial void Patch(CustomerDto input, Customer target);
}
```

These declarations preserve the target instance. Explicit ignore attributes and false conditions
leave existing values intact without invoking setters. Conventions, rename paths and converters
operate on eligible members; an explicitly mapped immutable target diagnoses `RESULTMAP003`.
A null source member is assigned to a nullable target or rejected for a non-nullable target.
`[MapSkipNull]` is an update-only, method-wide opt-in to omit null source values before conversion.
A null conversion result cannot be assigned to a non-nullable reference target.

For explicit partial updates, the application can expose a Boolean presence marker for each
optional input member (for example `HasNotes` alongside `Notes`) and use
`[MapCondition("Notes", "HasNotes")]` on its update method. A false marker leaves the existing
member untouched without reading the corresponding input value. A true marker assigns the
provided value, clears a nullable target when the value is null, or rejects null for a
non-nullable target. Do not combine this contract with `[MapSkipNull]` when explicit null must
clear the target; that policy intentionally skips null even for a present member. The marker must
be derived by the application from its request/transport semantics; a plain nullable DTO member
alone cannot distinguish an omitted input from explicit null. No Union dependency is required.

Updates replace nested values using the existing creation/conversion plan (including collection
replacement or existing implicit conversions); they do not merge collections, detect patch
presence or run atomically. A failure can leave previous assignments in place. A recursive
back-edge through the updated root is rejected rather than creating a second root. Struct,
interface, scalar and collection destinations are not eligible as update roots.

## Query projections

Opt in to a structural expression rather than an executable mapping by declaring a
parameterless projection method. The method is independent of creation and update methods.

```csharp
using System;
using System.Linq;
using System.Linq.Expressions;
using ResulTus.Mapper;

public sealed class ProjectionProduct
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class ProjectionProductDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}

[Mapper]
public partial class ProjectionProductMapper
{
    public partial ProjectionProductDto Create(ProjectionProduct source);
    public partial Expression<Func<ProjectionProduct, ProjectionProductDto>> Projection();
}

public static class ProductQueries
{
    public static IQueryable<ProjectionProductDto> SelectProducts(IQueryable<ProjectionProduct> products)
        => products.Select(new ProjectionProductMapper().Projection());
}
```

The generated lambda contains member access, construction/initialization and supported standard
scalar conversions. It does not call the creation or update method, compile a delegate, invoke
another expression or enumerate/materialize the query. A query provider decides whether and
how to evaluate its expression; no provider-specific translation is guaranteed.

Supported projection subset:

- Non-nullable object roots with a constructible target, including constructor DTOs, fields and
  init-only setters. Filter out null source rows before using the expression; it has no runtime
  root null guard.
- Scalar identity and implicit built-in conversions (primitive numeric values, booleans, strings,
  enums and recognized framework scalars, including compatible nullable variants).
- Convention and explicit dotted paths, ignores and boolean conditions. Null intermediate paths
  and false conditions produce the destination member's default value; an ignored writable
  target is not assigned. Getter expressions in null checks may be evaluated more than once.
  Treat source getters as pure. Nullable annotations are not runtime guarantees.
- Acyclic nested reference DTO construction is inlined: conventional readable class/interface
  child sources map to constructible concrete class/record child targets, including constructor
  DTOs and writable initializers. Nested members use convention (as ordinary nested mapping);
  existing explicit paths/conditions apply at the declared projection boundary. A nullable child
  or nullable intermediate path produces the destination member's default instead of constructing
  the nested DTO. False conditions use the same default. Repeated sibling child types are
  independent; recursive type pairs (including expanding generic definitions) are rejected.
- Unsupported scalar/user-defined conversions, applicable custom converters, cyclic nested
  construction, collections, unions, nested object struct targets and ref-return members
  report `RESULTMAP008` instead of emitting an executable mapping fallback.
  `[MapSkipNull]` is update-only.

The generator emits nested `new`/member initialization and conditional expressions directly;
it does not materialize queries, invoke mapping helpers or compile delegates. Scalar flattening
through nested source objects remains supported. Guarded and nested source getters may be read
more than once; treat them as pure. This is a structural expression contract, not a promise of
SQL translation by any provider. Trimming/Native AOT is limited to construction of shapes the
compiler and BCL can emit safely: on the tested SDK, property/member initializers can emit
`Expression.Bind(MethodInfo, Expression)` and report IL2026; use constructor-only DTO projection
shapes in the supported AOT construction path. No trimming warning is suppressed.

## Convention mapping

- Source and target readable instance properties and public instance fields are matched by exact
  ordinal name; inherited members are included, and an interface source contributes its interface
  properties. Properties take precedence when a property and a field share a name.
- A target is built with an accessible parameterless constructor and an object initializer, or else
  with an accessible constructor whose every parameter maps from a source member (member names
  match constructor parameter names; `[MapProperty]` also works on constructor parameters).
  Properties and public fields already assigned through the constructor are not set again; `init`
  and `required` members are assigned through the object initializer. Struct targets use their
  parameterless constructor.
- Writable target properties, public writable fields and constructor parameters without a mapped
  source member produce `RESULTMAP005`; read-only target members are ignored. Source members without
  a target are ignored.
- Same types (ignoring reference nullability) and implicit conversions map directly.
- Enums map to `string` through `ToString()` (nullable enums keep `null` through `?.ToString()`),
  and strings map to enums through `global::System.Enum.Parse<TEnum>` (nullable strings map `null`
  to `default` of the target; invalid names throw `ArgumentException`). Collection and dictionary
  elements use the same conversions; use `[MapConverter]` for custom formats or case-insensitive
  parsing.
- Nested object pairs get one private helper per type pair. Recursive mapping pairs track source
  object identity by reference for the duration of one top-level map, including nested collection
  and dictionary elements. A target that can be constructed before a recursive member is assigned
  is registered first, so self-references, mutual cycles and repeated references through that pair
  reuse the same target. Cycles that re-enter before constructor arguments or `init`/`required`
  assignments finish, or re-enter a differently configured top-level mapping, throw
  `InvalidOperationException` rather than recurse indefinitely. Non-recursive helper graphs
  do not allocate tracking state. A nullable source nested object maps to `null` when the
  target member is nullable; otherwise it is passed through.
- Collections map arrays and `IEnumerable<T>` sources (excluding `string` and dictionaries) to
  arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`,
  `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` and `IReadOnlySet<T>`. Elements convert
  recursively and nullable source collections map to `null` when the target collection is nullable.
  Generated helpers use loops with pre-sized capacity from array `Length` or the supported
  collection interfaces' `Count`, not from a coincidentally named property of an enumerable.
  Array results contain exactly the enumerated elements even if a collection's count changes;
  an unknown count uses a list buffer. No LINQ or delegates are used for these loops.
- Dictionaries map `Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>` and
  `IReadOnlyDictionary<TKey, TValue>` targets from dictionary sources or sequences of
  `KeyValuePair<TKey, TValue>`; keys and values convert through the same conversion pipeline,
  entries are processed in source enumeration order, and nullable sources map to `null` when the
  target is nullable. If multiple keys map to the same target key under the target dictionary's
  default equality comparer, the last enumerated value wins (including converted key collisions).
  A non-dictionary source targeting a dictionary reports `RESULTMAP004`.
- A top-level reference source throws `ArgumentNullException` when `null`, unless the source
  parameter is nullable and the target return type is nullable: then `null` returns `default`
  (`null`) and non-null sources map normally. A top-level `Nullable<T>` source parameter is not
  supported (`RESULTMAP002`).
- A mapping method returning a nullable target type keeps the nullability of the constructed target;
  nullable value targets such as `Point?` are supported.

## Flattening and source paths

When a target writable property or constructor parameter has no exact-name source property, the
generator looks for a unique source property path of up to four segments whose concatenated names
equal the target name (`Customer.Name` → `CustomerName`, `Customer.Address.City` →
`CustomerAddressCity`). An exact-name source property always wins, `[MapIgnoreSource]` on a
top-level member excludes every flattened path through it, and two paths that flatten to the same
name report `RESULTMAP007`. `[MapProperty]` accepts the same dotted path as an explicit source,
which also resolves an otherwise ambiguous name.

Flattened access is null-safe: when an intermediate segment is nullable the generated expression
uses `?.`, a nullable leaf maps `null`, and a value leaf behind a nullable chain evaluates the path
once and maps the target default when the chain is `null`. The generated code stays plain C# with
no reflection.

```csharp
using ResulTus.Mapper;

public sealed class InvoiceAddress
{
    public string City { get; set; } = "";
    public string Zip { get; set; } = "";
}

public sealed class InvoiceCustomer
{
    public string Name { get; set; } = "";
    public InvoiceAddress? Address { get; set; }
}

public sealed class Invoice
{
    public InvoiceCustomer? Customer { get; set; }
    public string Label { get; set; } = "";
}

public sealed class InvoiceDto
{
    public string? CustomerName { get; set; }
    public string? CustomerAddressCity { get; set; }
    public string Label { get; set; } = "";
}

public sealed class InvoiceSummaryDto
{
    public string? CityLabel { get; set; }
    public string Label { get; set; } = "";
}

[Mapper]
public partial class InvoiceMapper
{
    public partial InvoiceDto ToDto(Invoice source);

    [MapProperty("Customer.Address.City", "CityLabel")]
    public partial InvoiceSummaryDto ToSummary(Invoice source);
}
```

```csharp
using ResulTus.Mapper;

var invoice = new Invoice
{
    Customer = new InvoiceCustomer
    {
        Name = "Ann",
        Address = new InvoiceAddress { City = "Madrid", Zip = "28001" },
    },
    Label = "INV-1",
};

var invoiceDto = new InvoiceMapper().ToDto(invoice);
var invoiceSummary = new InvoiceMapper().ToSummary(invoice);
string invoiceText = $"{invoiceDto.CustomerName}|{invoiceDto.CustomerAddressCity}|{invoiceSummary.CityLabel}";
```

## Declarative configuration

Configuration attributes apply to a mapping method; strict coverage policies can also be set on the mapper class:

| Attribute | Effect |
| --- | --- |
| `[MapProperty("Source", "Target")]` | Maps a target writable property, public field or constructor parameter from the named source member or dotted source path (`Customer.Address.City`) instead of the same-named one. Repeatable. |
| `[MapStrictSource(true)]` | On a mapper class or mapping method, requires every readable root source member in an object mapping to be used or explicitly excluded; a method setting overrides the mapper. |
| `[MapStrictTarget(true)]` | On a mapper class or mapping method, requires a target left unmapped by a source exclusion to be explicitly ignored. A method setting overrides the mapper; `false` restores legacy behavior. |
| `[MapIgnoreSource("Member")]` | Excludes a source member from convention matching; a target member with the same name stays at its default value. |
| `[MapIgnoreTarget("Member")]` | Skips a writable target property or field without requiring a source member. |
| `[MapCondition("TargetProperty", "ConditionProperty")]` | Assigns the target writable member only when the named readable `bool` source member is true; otherwise the target keeps `default`. |
| `[MapConverter]` | Marks a helper method on the mapper class as a custom conversion for its parameter→return type pair. |

`[MapStrictSource(true)]` checks object creation, update and projection at compile time. Constructor arguments, actual target assignments (including dotted/flattened paths) and emitted conditions consume their respective root members. Nested descendants are not audited individually; static members, indexers and inaccessible members are outside the readable root set. Explicit `[MapIgnoreSource]` exclusions count as decisions. Ignoring a target alone does not account for an otherwise unused source member. Unused roots report `RESULTMAP009` in ordinal member order. Set `[MapStrictSource(false)]` on a method to override its mapper's opt-in. The default remains unchanged; this policy adds no runtime behavior.

`[MapConverter]` helpers may be static or instance methods; they must be non-generic with one
by-value parameter and a non-void return. A matching converter takes precedence over convention
mapping for that pair of types. Two converters for the same pair report `RESULTMAP006`.

```csharp
using System.Globalization;
using ResulTus.Mapper;

public sealed class AuditEntry
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string Actor { get; set; } = "";
    public string Details { get; set; } = "";
    public bool IncludeDetails { get; set; }
    public string Secret { get; set; } = "";
}

public sealed class AuditEntryDto
{
    public int Id { get; set; }
    public string Timestamp { get; set; } = "";
    public string Actor { get; set; } = "";
    public string? Details { get; set; }
}

[Mapper]
public partial class AuditMapper
{
    [MapCondition("Details", "IncludeDetails")]
    [MapIgnoreSource("Secret")]
    public partial AuditEntryDto ToDto(AuditEntry source);

    [MapConverter]
    private static string FormatTimestamp(DateTime value)
        => value.ToString("O", CultureInfo.InvariantCulture);
}
```

```csharp
using ResulTus.Mapper;

var auditDto = new AuditMapper().ToDto(new AuditEntry
{
    Id = 1,
    Timestamp = new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc),
    Actor = "ann",
    Details = "changed",
    IncludeDetails = true,
    Secret = "hidden",
});

string actor = auditDto.Actor;
```

Records and structs work as targets too; positional records are built through their primary
constructor:

```csharp
using ResulTus.Mapper;

public sealed class ProductEntity
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
}

public sealed record ProductDto(int Id, string Name);

[Mapper]
public partial class ProductMapper
{
    [MapProperty("Title", "Name")]
    public partial ProductDto ToDto(ProductEntity source);

    [MapProperty("Name", "Title")]
    public partial ProductEntity ToEntity(ProductDto source);
}
```

```csharp
using ResulTus.Mapper;

var productDto = new ProductMapper().ToDto(new ProductEntity { Id = 3, Title = "Pen" });
var productEntity = new ProductMapper().ToEntity(productDto);
```


## Explicit reverse mapping

The two `ProductMapper` declarations above are the forward and reverse directions.
Each is a separate generated creation mapping with its own signature, configuration,
constructor selection and conversion plan. No additional reverse attribute is needed.
A rename is declared twice because the source and destination roles change.

For a custom bijection, declare both type-pair converters with `[MapConverter]`: for
example, `CustomerNumber → int` reads the value of a strongly typed number and
`int → CustomerNumber` constructs that number. The generator selects the converter
for the exact direction; it never reverses or proves the semantics of the forward
helper. The explicit-pair tests and packed/AOT consumers exercise this example with
nullable notes. This proves that particular pair, not every custom converter.

Use `[MapStrictSource(true)]` and `[MapStrictTarget(true)]` to require explicit
accounting for the supported source/target coverage rules. An unconsumed source root
is diagnosed by RESULTMAP009, an ambiguous flattening path by RESULTMAP007, and an
ambiguous conversion type pair by RESULTMAP006. These are ordinary mapping
diagnostics, not proofs of invertibility. Nested descendants are not audited
individually by strict source coverage.

A round trip is only promised for the represented values of a deliberately bijective
pair. Omitted members cannot be reconstructed: explicitly exclude them on the
appropriate direction, and a newly created destination retains its own default for
the excluded member. A many-to-one formatting or enum conversion, a conditional
assignment that omits a value, a flattening that discards other nested information, or
a nullable/default conversion can lose information even when both generated methods
compile. Supply a separate reverse mapping and explicit converters for the values
that can be recovered; otherwise keep the transformation one-way. Nullable values
are preserved only where both directions support the same null policy. Existing
constructor, required/init-member and creation/update constraints still apply. An
update is not an inverse creation, does not restore prior state, and is not atomic.
No automatic inversion, reflection, tracking or new runtime API is introduced.


## Union interoperability

`Option<T>` and `Either<TLeft, TRight>` from `ResulTus.Union` are mapped structurally without a
compile-time reference from the generator to the Union assembly: the generator recognizes the types
by metadata name and emits calls to `Option<T>.Some`/`None`, `Match`, and
`Either<TLeft, TRight>.Left`/`Right`.

- `Option<T>` maps to `Option<U>` by converting the `Some` payload and keeping `None`.
- `Option<T>` maps to a nullable target (reference or `Nullable<U>`) by converting the `Some`
  payload and mapping `None` to `default`.
- A nullable source maps to `Option<U>` (`null` → `None`, a value → `Some` converted); a
  non-nullable source wraps the converted value in `Some`.
- `Either<TLeft, TRight>` maps to `Either<TLeft2, TRight2>`, preserving the active side and converting
  each payload.

```csharp
using ResulTus.Mapper;
using ResulTus.Union;

public sealed class SearchHit
{
    public string Id { get; set; } = "";
}

public sealed class SearchHitDto
{
    public string Id { get; set; } = "";
}

public sealed class SearchQueryResult
{
    public Option<SearchHit> Best { get; set; }
    public string? Highlight { get; set; }
    public Either<int, SearchHit> Result { get; set; }
}

public sealed class SearchQueryResultDto
{
    public Option<SearchHitDto> Best { get; set; }
    public Option<string> Highlight { get; set; }
    public Either<long, SearchHitDto> Result { get; set; }
}

[Mapper]
public partial class SearchMapper
{
    public partial SearchQueryResultDto ToDto(SearchQueryResult source);
}
```

```csharp
using ResulTus.Union;

var searchDto = new SearchMapper().ToDto(new SearchQueryResult
{
    Best = Option<SearchHit>.Some(new SearchHit { Id = "hit-1" }),
    Highlight = "term",
    Result = Either<int, SearchHit>.Right(new SearchHit { Id = "hit-2" }),
});

bool hasBest = searchDto.Best.IsSome;
```

Generated `[Union]` wrappers support exhaustive explicit variant mappings: declare a partial mapping method and one `[MapConverter]` per exact source nested variant and destination nested variant. At least one explicit variant pair selects this path. All source variants must map exactly once; conflicting whole-wrapper converters are rejected. The generated code calls named `Match` branches and destination factories, evaluates only the active converter, and never infers variant names. With `[MapFallible]`, matching Result converters return their exact failure and exceptions propagate. For other union families use a converter or
manual code for those types.

## Diagnostics

| Id | Meaning |
| --- | --- |
| `RESULTMAP001` | Unsupported mapper type shape (must be a top-level, non-static, non-generic, non-record partial class). |
| `RESULTMAP002` | Unsupported mapping method shape (instance, non-generic, public/internal `partial` definition, one by-value source parameter and non-void return, or by-value source and class target with void return; non-`Nullable<T>` source). |
| `RESULTMAP003` | Invalid mapping configuration (`[MapProperty]`, `[MapIgnoreSource]`, `[MapIgnoreTarget]`, `[MapCondition]`, `[MapSkipNull]` target/source/duplicates/conflicts). |
| `RESULTMAP004` | Unsupported member conversion (no implicit conversion, converter, collection mapping or object mapping). |
| `RESULTMAP005` | Target construction failure or unmapped target member. |
| `RESULTMAP006` | Invalid or ambiguous `[MapConverter]` method. |
| `RESULTMAP007` | Two or more flattened source paths match the same target member; map it explicitly with `[MapProperty]` or skip it with `[MapIgnoreTarget]`. |
| `RESULTMAP008` | Unsupported structural projection; use a supported scalar path or acyclic nested reference DTO, ignore the member, or use ordinary creation mapping. |
| `RESULTMAP009` | Opt-in strict source coverage found an unused readable root member; map it or exclude it explicitly with `[MapIgnoreSource]`. |

All diagnostics are errors; a mapper with any diagnostic emits no generated source. Generated code
contains no reflection calls, no `Activator`, no `typeof` and no runtime type discovery.

## AOT, trimming and limits

- Generated mappers are plain C# methods, so they run unchanged under trimming and Native AOT; the
  repository's AOT smoke sample exercises nested objects, collections, `Option` and a condition under
  trimmed and Native AOT publish.
- The state/target type stays fixed per method; there is no async mapping or runtime configuration.
- Same-typed reference properties and collections are copied by reference; use a `[MapConverter]` if
  a copy is required.
- Unsupported collection or dictionary target types (for example `Queue<T>` or
  `SortedDictionary<TKey, TValue>`) are rejected with `RESULTMAP004`; map through a converter or a
  supported DTO shape.
- Convention flattening inspects at most four segments and does not descend into scalars, enums,
  collections, `Option` or `Either`; paths beyond that depth or through those types need
  `[MapProperty]` or an intermediate nested target type.
- Measured benchmarks compare generated mapping against Mapster 10.0.16 and hand-written code
  (`docs/performance.md` Mapper section); the generated mapper matches hand-written allocation and
  is 1.3x–2.6x faster than Mapster across the measured shapes. Mapster is a benchmark-only
  reference.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
