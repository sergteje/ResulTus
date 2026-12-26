---
name: resultus-serialization
description: "Trigger: ResulTus.Serialization, ResultJsonConverter, AddResulTusConverters, JSON result, AOT serialization. Serialize and deserialize ResulTus results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when configuring `System.Text.Json` for `Result<T>`, `Result<TSuccess, TError>`, unit `Result`, `Error` or `ErrorType`, or when deserializing a result in trimmed or Native AOT code.

## Hard Rules

- Wire format is fixed: `{"isSuccess":true,"value":<value>}` for success; `{"isSuccess":false,"error":{...}}` for shared-error failure; unit result has `isSuccess` and optional `error`.
- By default missing required properties throw `JsonException`, unknown properties are ignored, and `ErrorType` names match case-insensitively. For strict envelope validation, opt in using `AddResulTusConverters(strictValidation: true)` or pass `strictValidation: true` to each closed metadata-bound converter (and `UnitResultJsonConverter`). The strict reader rejects duplicate, unknown and contradictory envelope fields; it does not change payload converters or the wire format.
- For strict Error reading, use the separate `errorReadOptions` argument of `AddResulTusConverters(strictValidation, errorReadOptions)`: `ErrorJsonReadOptions.RejectDuplicateMembers` rejects repeated recognized Error members; combine with `RejectUnknownMembers` or use either independently. For direct registration pass the policy to `ErrorJsonConverter`, `UnitResultJsonConverter` or the metadata-bound `ResultJsonConverter<T>` overload. Typed error payloads remain governed by their converter or metadata, and arbitrary payloads are not recursively checked. The wire is unchanged.
- Register converters with `options.AddResulTusConverters()` once, before first use of the options instance. Do not mutate frozen options.
- In trimmed or Native AOT applications, use the public `ResultJsonConverter<T>` or `ResultJsonConverter<TSuccess, TError>` with source-generated `JsonTypeInfo<T>` values; the reflection-based serializer overloads emit `IL2026`/`IL3050`.
- Never invent a different envelope shape or silently coerce a malformed result into failure; deserialization failures are exceptions by design.

## Decision Gates

| Context | Approach |
| --- | --- |
| Normal runtime serialization | `options.AddResulTusConverters()` |
| Trimmed or Native AOT | Source-generated `JsonSerializerContext` plus `ResultJsonConverter<T>` / `ResultJsonConverter<TSuccess, TError>` |
| Serialize a carrier containing a result | Use the generated context's `JsonTypeInfo<TCarrier>` and register the result converter |
| Typed failure with custom error | Ensure the error type has a converter or use a `JsonTypeInfo<TError>` in the typed converter |
| Unit result | Register the same options; unit result has no value property |

## Execution Steps

1. Add `using ResulTus.Serialization;` and call `new JsonSerializerOptions(...).AddResulTusConverters()` where needed.
2. For AOT/trimming create or use a source-generated `JsonSerializerContext` exposing `JsonTypeInfo<T>` for payloads and errors.
3. Construct `ResultJsonConverter<T>(typeInfo)` or `ResultJsonConverter<TSuccess, TError>(successTypeInfo, errorTypeInfo)` and add it to options.
4. Serialize/deserialize through generated `JsonTypeInfo` overloads.
5. Keep error types serializable with the expected shape; verify round-trip success and failure.

## Output Contract

Return serialization setup and usage that preserves the fixed envelope, uses AOT-safe converter overloads when trimming is enabled, and reports malformed JSON as `JsonException`.

## References

No additional local files; this skill is self-contained.
