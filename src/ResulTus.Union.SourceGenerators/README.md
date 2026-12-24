# ResulTus.Union.SourceGenerators — `[Union]` discriminated unions

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Union.SourceGenerators?label=nuget)](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Union.SourceGenerators?label=downloads)](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators)

The incremental generator behind `[Union]` in
[`ResulTus.Union`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union/README.md). It
turns a partial class or record whose nested types are the alternatives into a closed discriminated
union: factories, implicit conversions, `IsX`, `TryGetX`, exhaustive `Match`, equality/hashing and,
for classes, `==`/`!=`. No reflection runs at runtime.

## Install

```bash
dotnet add package ResulTus.Union
dotnet add package ResulTus.Union.SourceGenerators
```

## Usage

```csharp
using ResulTus.Union;

[Union]
public partial record UnionGeneratedShape
{
    public sealed record Circle(double Radius);
    public sealed record Square(double Side);
}
```

```csharp
UnionGeneratedShape shape = UnionGeneratedShape.FromSquare(new UnionGeneratedShape.Square(2));
string label = shape.Match(circle => "circle", square => "square");
```

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `RESULTUNION001` | Error | The `[Union]` type must be declared `partial`. |
| `RESULTUNION002` | Error | The `[Union]` type must be a non-static, non-generic class or record class. |
| `RESULTUNION003` | Error | The `[Union]` type must declare at least two nested variant types. |
| `RESULTUNION004` | Error | A nested variant must be a non-static, non-generic type. |

## .NET 11 native unions

.NET 11 ships native `union` declarations. Use them for plain type alternations; use `[Union]` for
the generated `Match`/`TryGet`/equality shape and for projects targeting .NET 8–10 as well.

## Related packages

- [`ResulTus.Union`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union/README.md) —
  `Option<T>`, `Either<TLeft, TRight>`, `Union<T1, T2>` and the `UnionAttribute` this generator reads.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Union guide](https://github.com/sergteje/ResulTus/blob/main/docs/union.md) — types, generator,
  interoperability, wire format and limitations.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).
