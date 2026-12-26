---
name: resultus-union
description: "Trigger: ResulTus.Union, Option, Either, Union, AddResulTusUnionConverters, [Union]. Compose optional values, alternatives and discriminated unions."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when modeling absence with `Option<T>`, two alternatives with `Either<TLeft, TRight>`, a fixed pair with `Union<T1, T2>`, or a generated discriminated union with `[Union]`, including conversion and JSON serialization.

## Hard Rules

- `Option<T>` defaults to `None`; use `Some(value)`/`None`, `Match` and safe access; never use it as a substitute for a result carrying an error code unless converting with `ToResult`.
- `Zip` combines present options; `OrElse` and `GetValueOrElse` invoke fallbacks only for `None`. `BiMap` transforms only the active Either/Union side.
- `Either<TLeft, TRight>` uses `Left`/`Right`; `Union<T1, T2>` uses `First`/`Second`; defaults are `Left(default)`/`First(default)`.
- `[Union]` types must be `partial` records/classes with at least two nested non-static, non-generic variant types; require `ResulTus.Union.SourceGenerators` for generation.
- Interop helpers live in `UnionResultExtensions`: `ToResult`, `ToOption`, `ToEither`. Convert absence to failure explicitly (`option.ToResult(Error.NotFound(...))`) instead of throwing.
- JSON uses `AddResulTusUnionConverters()` and a fixed wire shape: `Option` `isSome`/`value`, `Either` `isLeft`/`left`/`right`, `Union` `isFirst`/`first`/`second`; property naming policy is ignored.
- Compatible JSON reading retains the last valid duplicate and skips unknown envelope members. Enable `UnionJsonReadOptions.Strict` to reject duplicates and None envelopes carrying a value; optionally combine with `RejectUnknownMembers`. Either/Union contradictory branches are always invalid. Policies do not recurse into payloads or alter writes. Identical factory registration is idempotent; use new options for different policies.
- Native AOT callers construct `OptionJsonConverter<T>`, `EitherJsonConverter<TLeft, TRight>` or `UnionJsonConverter<T1, T2>` with source-generated `JsonTypeInfo<T>` values, optionally passing `UnionJsonReadOptions` as the last constructor argument.
- Use `Match`/safe `TryGetValue` instead of null checks; `Option` value equality and hashing work out of the box.

## Decision Gates

| Need | Type/API |
| --- | --- |
| Optional value, absence is normal | `Option<T>` (`Some`/`None`, `Match`, `Map`, `Bind`, `Filter`) |
| Success/failure with typed alternatives | `Either<TLeft, TRight>` or `Result` when error semantics fit |
| Simple two-value union | `Union<T1, T2>` |
| Named case hierarchy with generated matching | `[Union]` partial type + source generator |
| Absence to `Result` | `ToResult(Error.NotFound(...))` |
| Result to absence | `ToOption()` |
| JSON round-trip | `AddResulTusUnionConverters()`; AOT converters for trimmed apps |

## Execution Steps

1. Choose `Option`, `Either`, `Union<T1,T2>` or `[Union]` from the domain shape.
2. Model variants as nested records for `[Union]`.
3. Use `Match` or `TryGet` for total handling; avoid default assumptions except documented defaults.
4. Convert to/from `Result` with `ToResult`/`ToOption` at boundaries.
5. Register `AddResulTusUnionConverters()` when serializing; supply `JsonTypeInfo` converters in AOT apps.

## Output Contract

Return code with the chosen union shape, exhaustive matching/conversion and serialization setup, noting generated source requirements for `[Union]`.

## References

No additional local files; this skill is self-contained.
