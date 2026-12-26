# ResulTus.Union — Option, Either, Union and generated discriminated unions

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Union?label=nuget)](https://www.nuget.org/packages/ResulTus.Union)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Union?label=downloads)](https://www.nuget.org/packages/ResulTus.Union)

`ResulTus.Union` adds functional composition types to the ResulTus ecosystem: `Option<T>`,
`Either<TLeft, TRight>`, `Union<T1, T2>` and the `[Union]` attribute used by
[`ResulTus.Union.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union.SourceGenerators/README.md).
They are `readonly record struct` values with no heap allocation on either branch and no naked
`Value` property.

## Install

```bash
dotnet add package ResulTus.Union
dotnet add package ResulTus.Union.SourceGenerators
```

## Dependencies

[`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the `Result`
and `Error` types used only by the optional boundary conversions. The JSON converters use the
in-box `System.Text.Json`; no extra package reference is added.

## What you get

| Type | Shape | Equality |
| --- | --- | --- |
| `Option<T>` | `Some(T)` / `None` (default is `None`) | value equality and hashing |
| `Either<TLeft, TRight>` | `Left(TLeft)` / `Right(TRight)` (default is `Left(default)`) | value equality and hashing |
| `Union<T1, T2>` | `First(T1)` / `Second(T2)` (default is `First(default)`) | value equality and hashing |
| `[Union]` type | nested variants become a closed discriminated union | generated `Equals`/`GetHashCode` |

`Option<T>` exposes `IsSome`/`IsNone`, `Match`, `TryGetValue`, `GetValueOrDefault`, `GetValueOr`,
`Map`, `Bind`, `Filter`, `Zip`, `OrElse` and `GetValueOrElse`. `Either` and `Union` expose their state flags, `Match`, safe access,
and `BiMap` to map either active alternative without changing its side. Interop helpers live in `UnionResultExtensions`: `ToResult`, `ToOption` and
`ToEither`.

## Usage

```csharp
using ResulTus;
using ResulTus.Union;

Option<int> found = Option<int>.Some(42);
Option<int> missing = Option<int>.None;

string text = found.Match(value => $"value:{value}", () => "missing");
Result<int> asResult = missing.ToResult(Error.NotFound("NOT_FOUND"));
```

```csharp
using ResulTus.Union;

[Union]
public partial record UnionReadmeOutcome
{
    public sealed record Pass(int Value);
    public sealed record Fail(string Reason);
}
```

```csharp
UnionReadmeOutcome outcome = new UnionReadmeOutcome.Pass(3);
string described = outcome.Match(
    pass => $"pass:{pass.Value}",
    fail => $"fail:{fail.Reason}");
```

## Serialization

```csharp
using System.Text.Json;
using ResulTus.Union;
using ResulTus.Union.Serialization;

var jsonOptions = new JsonSerializerOptions().AddResulTusUnionConverters();
string json = JsonSerializer.Serialize(Option<int>.Some(42), jsonOptions);
```

The wire shape is fixed (`isSome`/`value`, `isLeft`/`left`/`right`, `isFirst`/`first`/`second`) and
ignores `PropertyNamingPolicy`. Native AOT callers construct `OptionJsonConverter<T>`,
`EitherJsonConverter<TLeft, TRight>` or `UnionJsonConverter<T1, T2>` with the `JsonTypeInfo<T>` from
their source-generated `JsonSerializerContext`.

## Related packages

- [`ResulTus.Union.SourceGenerators`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union.SourceGenerators/README.md)
  — the `[Union]` generator (`RESULTUNION001`-`RESULTUNION004`).
- [`ResulTus`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus/README.md) — the result
  types the boundary conversions target.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Union guide](https://github.com/sergteje/ResulTus/blob/main/docs/union.md) — types, generator,
  interoperability, wire format and limitations.

## JSON compatibility boundaries

The compatible Option, Either and Union readers process recognized members in input order. Repeated discriminants or repeated payloads for a single branch retain their last valid value. Either and Union still reject both branches together. Option reads a supplied value even for None, so an invalid payload can throw before it is discarded.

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

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
