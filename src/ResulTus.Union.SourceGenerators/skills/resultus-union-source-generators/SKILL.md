---
name: resultus-union-source-generators
description: "Trigger: ResulTus.Union.SourceGenerators, [Union], RESULTUNION, generated union cases. Generate discriminated union members and fix union diagnostics."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when declaring `[Union]` discriminated unions, fixing `RESULTUNION001`-`RESULTUNION004`, or deciding between generated unions and native .NET 11 union declarations.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- Reference `ResulTus.Union` for `[Union]`/`UnionAttribute` and `ResulTus.Union.SourceGenerators` for generation; generated unions need no reflection.
- The `[Union]` type must be a non-file-local, non-static, non-abstract `partial` class or record class without a primary constructor or ref-like type parameters (`RESULTUNION001`/`002`). Nested unions require every containing class, record or non-ref-like struct to be partial and non-file-local.
- Generic unions and their containing declarations retain their constraints; variants may reference outer type parameters but cannot introduce their own. Avoid shadowing type parameters or names colliding with generated members.
- Declare at least two nested variant types (`RESULTUNION003`); each variant must be non-static and non-generic (`RESULTUNION004`).
- The generator produces exhaustive `Match`, safe `TryGet` access, value equality/hashing and factory methods such as `FromVariant(...)`; consume failures via `Match`, not arbitrary cast.
- Prefer native .NET 11 `union` declarations for plain alternations; use `[Union]` when generated `Match`/`TryGet`/equality is needed or when targeting multiple frameworks.
- Variants are the final domain cases; do not add runtime registry or scanning.

## Decision Gates

| Diagnostic/situation | Action |
| --- | --- |
| `RESULTUNION001` | Add `partial` to the `[Union]` type |
| `RESULTUNION002` | Use a non-file-local, non-static, non-abstract class or record class without a primary constructor, ref-like or shadowing type parameter or generated name collision; use supported partial containers for nested unions |
| `RESULTUNION003` | Declare at least two nested variants |
| `RESULTUNION004` | Make each nested variant non-static and non-generic |
| Plain type alternation on .NET 11 | Consider native `union`; use `[Union]` for generated helpers/multi-target |
| Serialize union | Use `ResulTus.Union` JSON converters and `JsonTypeInfo` in AOT |

## Execution Steps

1. Add both packages and `using ResulTus.Union;`.
2. Declare a `partial` record/class with `[Union]` and two or more nested variant types.
3. Build and resolve all `RESULTUNION` diagnostics.
4. Construct variants directly or via generated `From<Variant>` and consume with `Match`/`TryGet`.
5. Add serialization converters when the union crosses a JSON boundary.

## Output Contract

Return a valid `[Union]` declaration, generated member usage and any diagnostic fixes by id without resorting to reflection.

## References

No additional local files; this skill is self-contained.
