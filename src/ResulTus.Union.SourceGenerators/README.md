# ResulTus.Union.SourceGenerators — `[Union]` discriminated unions

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Union.SourceGenerators?label=nuget)](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Union.SourceGenerators?label=downloads)](https://www.nuget.org/packages/ResulTus.Union.SourceGenerators)

The incremental generator behind `[Union]` in
[`ResulTus.Union`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Union/README.md). It
turns a partial class or record (including generic and supported nested declarations) whose nested types are the alternatives into a closed discriminated
union: factories, implicit conversions, `IsX`, `TryGetX`, exhaustive `Match`, equality/hashing and,
for classes, `==`/`!=`. No reflection runs at runtime.

## Install

```bash
dotnet add package ResulTus.Union
dotnet add package ResulTus.Union.SourceGenerators
```

## Compiler compatibility

Compiler compatibility is separate from application runtime compatibility. This package is built
against Roslyn 5.12.0 and ships `analyzers/dotnet/roslyn5.12/cs/` assets. Use the .NET 11 SDK
(`11.0.x`, Roslyn 5.12 or later) for a supported build, even if your project targets .NET 8–10.
Stock .NET 8, 9 and 10 SDK compilers are not supported for these assets: the compiler may skip
them, resulting in missing source or diagnostics. A custom compiler or Visual Studio configuration
is outside the verified SDK matrix. See the [compiler compatibility guide](https://github.com/sergteje/ResulTus/blob/main/docs/compiler-compatibility.md).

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

Generic unions retain the type parameters and constraints of their declaration, with
non-generic nested variants referring to the outer parameters directly. Each closed instantiation
has its own typed alternatives, exhaustive `Match`, and equality.

```csharp
using ResulTus;
using ResulTus.Union;

[Union]
public sealed partial record UnionGeneratedDecision<T> where T : notnull
{
    public sealed record Accepted(T Value);
    public sealed record Rejected(Error Error);
}
```

Nested unions are supported inside partial, non-file-local classes, records and non-ref-like structs,
including generic containers, static classes and readonly structs. All containing declarations must be
partial. The generator preserves containing type names, modifiers, accessibility and constraints, and
fully qualifies factories and alternative types. A union may use its enclosing type parameters; do not
shadow them or use names that collide with generated members. Internal variants are permitted only
when the effective union accessibility is limited to the assembly. Interfaces, ref-like or file-local
containers, independently generic or ref-like variants, and ref-like type parameters are unsupported.

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `RESULTUNION001` | Error | The `[Union]` type must be declared `partial`. |
| `RESULTUNION002` | Error | The `[Union]` type must be a non-file-local, non-static, non-abstract class or record class without a primary constructor, ref-like or shadowing type parameter or generated name collision. Nested declarations require supported partial containers. |
| `RESULTUNION003` | Error | The `[Union]` type must declare at least two nested variant types. |
| `RESULTUNION004` | Error | A nested variant must be a non-static, non-generic, non-ref-like class, struct, enum or delegate at least as accessible as its union that does not derive directly from its union. |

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
