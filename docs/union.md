# Union

`ResulTus.Union` adds the functional composition vocabulary that complements `Result`: `Option<T>`,
`Either<TLeft, TRight>`, `Union<T1, T2>` and a source generator for attributed discriminated unions
(`[Union]`). The runtime types are `readonly record struct` values: they allocate nothing on either
branch, expose no naked `Value` property, compose with `Map`/`Bind`/`Match`, and never require a
`Result` to be constructed or consumed.

## Install

```bash
dotnet add package ResulTus.Union
dotnet add package ResulTus.Union.SourceGenerators
```

`ResulTus.Union` carries the runtime types, the JSON converters and the `[Union]` attribute, and
references `ResulTus` for the boundary conversions only. `ResulTus.Union.SourceGenerators` is the
Roslyn component that emits the members of `[Union]` types; it is only needed when that attribute is
used.

## Dependencies

- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the `Result`
  and `Error` types used by the optional boundary conversions.
- `System.Text.Json` ships with .NET, so the JSON converters add no package reference.

## Option&lt;T&gt;

`Option<T>` is either `Some` with a payload or `None`; `default(Option<T>)` is `None`.

```csharp
using ResulTus.Union;

Option<int> found = Option<int>.Some(42);
Option<int> missing = Option<int>.None;

string label = found.Match(value => $"value:{value}", () => "missing");
int orDefault = missing.GetValueOrDefault();
int orFallback = missing.GetValueOr(7);
```

Composition short-circuits `None` without invoking the callbacks:

```csharp
using ResulTus.Union;

Option<string> text = Option<int>.Some(3).Map(value => value.ToString());
Option<int> bound = Option<int>.Some(3)
    .Bind(value => value > 0 ? Option<int>.Some(value) : Option<int>.None);
Option<int> even = Option<int>.Some(4).Filter(value => value % 2 == 0);
```

Use `Zip` to pair two present options or combine them with a selector. A missing input produces
`None` without invoking the selector. `OrElse` lazily supplies another option; `GetValueOrElse`
lazily supplies a value. Both preserve `Some(null)`, and all callback arguments are validated even
when their branch is not selected.

```csharp
using ResulTus.Union;

var paired = Option<int>.Some(3).Zip(Option<string>.Some("three"));
var combined = Option<int>.Some(3).Zip(Option<int>.Some(4), static (a, b) => a + b);
var alternative = Option<int>.None.OrElse(static () => Option<int>.Some(7));
var value = Option<int>.None.GetValueOrElse(static () => 7);
```

A `Some(null)` reference payload stays distinct from `None`; use `TryGetValue` to read the payload.

## Either&lt;TLeft, TRight&gt;

`Either<TLeft, TRight>` is `Left` or `Right`; `default(Either<TLeft, TRight>)` is `Left(default)`.
`Map`/`Bind` operate on `Right`; `MapLeft` operates on `Left`. `BiMap` maps either side with the corresponding callback, preserving the active discriminant.

```csharp
using ResulTus.Union;

Either<string, int> parsed = Either<string, int>.Right(5);
Either<string, int> invalid = Either<string, int>.Left("not a number");

string outcome = parsed.Match(left => $"left:{left}", right => $"right:{right}");
Either<string, int> mapped = Either<string, int>.Right(5).Map(value => value * 2);
Either<int, int> remapped = Either<string, int>.Left("bad").MapLeft(left => left.Length);

Option<int> asOption = Either<string, int>.Right(5).ToOption();
Either<string, int> fromNone = Option<int>.None.ToEither("missing");
```

## Union&lt;T1, T2&gt;

`Union<T1, T2>` stores exactly one of two alternatives without boxing;
`default(Union<T1, T2>)` is `First(default)`. `BiMap`, like the Either counterpart, transforms only the active alternative.

```csharp
using ResulTus.Union;

Union<int, string> number = Union<int, string>.First(1);
Union<int, string> word = Union<int, string>.Second("one");

string rendered = number.Match(first => $"first:{first}", second => $"second:{second}");
```

## Source-generated unions (`[Union]`)

Mark a `partial` class or record with `[Union]` and declare its alternatives as nested types. The
generator emits one private field per alternative, `FromX` factories, implicit conversions from each
variant, `IsX` checks, `TryGetX` safe access, an exhaustive `Match`, equality/hashing and, for
classes, `==`/`!=`. No reflection runs at runtime.

```csharp
using ResulTus.Union;

[Union]
public partial record UnionShape
{
    public sealed record Circle(double Radius);
    public sealed record Square(double Side);
}
```

```csharp
UnionShape shape = new UnionShape.Circle(2);
string description = shape.Match(
    circle => $"circle:{circle.Radius}",
    square => $"square:{square.Side}");
bool isCircle = shape.IsCircle;
bool gotCircle = shape.TryGetCircle(out var circle);
```

The attributed type must be a non-file-local, non-static, non-abstract `partial` class
or record class without a primary constructor (positional records included); generic declarations
retain their type parameters and constraints. Nested unions may appear in partial non-file-local
classes, records and non-ref-like structs. Containers retain their declaration kind, modifiers,
accessibility and generic constraints. Alternatives are direct nested non-static, non-generic types,
and at least two are required. Nested variants may reference the outer type parameters but cannot
declare independent parameters. Internal variants require assembly-limited effective union
accessibility. Shadowing enclosing generic parameters and names colliding with generated members
are unsupported. Invalid shapes fail the build with `RESULTUNION001`–`RESULTUNION004`.

### .NET 11 native unions

.NET 11 ships native `union` declarations with `UnionAttribute` and `IUnion` in
`System.Runtime.CompilerServices`. Use the native declaration when it covers the case on every
target framework you ship; use `ResulTus.Union`'s `Option`/`Either`/`Union<T1, T2>` and `[Union]` for
the functional operations and for projects that also target .NET 8–10. Avoid importing both
`ResulTus.Union` and `System.Runtime.CompilerServices` when writing `[Union]` to keep the attribute
unambiguous.

## Interoperability with Result

The cross-cutting ResulTus modules keep operating on `Result`/`Error`; convert at the boundary:

```csharp
using ResulTus;
using ResulTus.Union;

Error missingError = Error.NotFound("NOT_FOUND", "No value");
Result<int> fromOption = Option<int>.None.ToResult(missingError);
Option<int> fromResult = Result<int>.Success(5).ToOption();
Either<string, int> fromTyped = Result<int>.Failure(Error.Failure("E1"))
    .ToEither<string, int>(error => error.Code);
Result<int> fromEither = Either<string, int>.Right(7).ToResult(left => Error.Failure(left));
```

## Serialization

The converters live in `ResulTus.Union.Serialization` and follow the fixed wire style of
`ResulTus.Serialization`: camelCase property names that ignore `PropertyNamingPolicy`, compatible reading by default, and deterministic shapes.

```text
Option<T>          {"isSome":true,"value":42}  | {"isSome":false}
Either<TLeft,TRight> {"isLeft":true,"left":7}  | {"isLeft":false,"right":"ok"}
Union<T1,T2>       {"isFirst":true,"first":3}  | {"isFirst":false,"second":"ok"}
```

Register the factory once, before the options instance is first used:

```csharp
using System.Text.Json;
using ResulTus.Union;
using ResulTus.Union.Serialization;

JsonSerializerOptions unionJsonOptions = new JsonSerializerOptions().AddResulTusUnionConverters();
string optionJson = JsonSerializer.Serialize(Option<int>.Some(42), unionJsonOptions);
```

For Native AOT, construct the closed converter with the `JsonTypeInfo<T>` a source-generated
`JsonSerializerContext` emits, exactly like `ResultJsonConverter<T>`:

```csharp
using System.Text.Json.Serialization;

[JsonSerializable(typeof(int))]
internal sealed partial class UnionSnippetJsonContext : JsonSerializerContext;
```

```csharp
using System.Text.Json;
using ResulTus.Union;
using ResulTus.Union.Serialization;

var unionContext = UnionSnippetJsonContext.Default;
var optionConverter = new OptionJsonConverter<int>(unionContext.Int32);
var unionAotOptions = new JsonSerializerOptions();
unionAotOptions.Converters.Add(optionConverter);
string aotOptionJson = JsonSerializer.Serialize(Option<int>.Some(42), unionAotOptions);
```

### Opt-in strict JSON reading

The default converter still reads recognized members in input order, retains the last valid
value of duplicates, and skips unknown members. Either and Union always reject both branches
together or a missing selected branch; Option traditionally reads and discards a supplied
value when its final discriminant is None.

Select the envelope policy per options instance:

```csharp
using System.Text.Json;
using ResulTus.Union;
using ResulTus.Union.Serialization;

var strictUnionOptions = new JsonSerializerOptions().AddResulTusUnionConverters(
    UnionJsonReadOptions.Strict | UnionJsonReadOptions.RejectUnknownMembers);
var parsedOption = JsonSerializer.Deserialize<Option<int>>(
    """{"value":42,"isSome":true}""", strictUnionOptions);
```

- `RejectDuplicateMembers` rejects repeated recognized discriminants and payload fields,
  even when values agree or the name is escaped.
- `RejectContradictoryMembers` rejects a supplied value in a None envelope (including null).
  Contradictory Either/Union branches and missing discriminants or selected payloads remain
  invalid in all modes.
- `Strict` combines these two recognized-member policies. `RejectUnknownMembers` is separate;
  enable it when the envelope cannot accept additional properties.
- Matching is case-sensitive and order-independent in strict mode. Payload converters retain
  their own rules: the checks do not recurse into arbitrary payload objects. Some(null) is still
  different from None, and a valid selected nullable payload remains legal.
- The write format never changes. Repeated registration with an identical policy is harmless;
  changing the policy requires a new options instance. Closed converters also accept the policy,
  including the overloads taking source-generated `JsonTypeInfo<T>` for AOT.

## Limitations

- `Option<T>`, `Either<TLeft, TRight>` and `Union<T1, T2>` are two-alternative shapes; higher arities
  are expressed with `Either`/`Option` nesting or with a generated `[Union]` type.
- `[Union]` supports non-file-local, non-static, non-abstract class and record class
  declarations (generic or nongeneric) without a primary constructor, and direct nested variants.
  Containing classes, records and non-ref-like structs must be partial and non-file-local. Interfaces,
  ref-like containers or type parameters, shadowing type parameters, generated name collisions and
  independently generic, static or ref-like variants are compile-time errors.
- A generated union has no public parameterless constructor; every instance is created through a
  factory or an implicit conversion.
- The `UnionJsonConverterFactory` path resolves the closed converter at runtime; Native AOT callers
  use the `JsonTypeInfo<T>` converter constructors.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
