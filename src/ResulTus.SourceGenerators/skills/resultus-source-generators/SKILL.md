---
name: resultus-source-generators
description: "Trigger: ResulTus.SourceGenerators, ResultErrors, ErrorFactory, RESULTGEN, generated error code. Generate typed error factories."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when defining error factories with `[ResultErrors]`/`[ErrorFactory]`, resolving `RESULTGEN001`-`RESULTGEN006`, or using generated `<MethodName>Code` constants.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- Reference `ResulTus` for `Error`, `ErrorType` and the attributes, and `ResulTus.SourceGenerators` explicitly for generation; the generator references no runtime package of its own.
- `[ResultErrors]` must be on a non-file-local `partial` type, and every enclosing type must be `partial`; generated factories are `static partial` methods returning `ResulTus.Error` with no body and no `out` parameter.
- The category must be an `ErrorType` member other than `ErrorType.None`; `None` is absence of an error, not a factory.
- Message templates are interpolated string content: `{id}` uses the method parameter name; literal braces use `{{` or `}}`; a `null` template produces an error with no message.
- The generator emits one `<MethodName>Code` constant per factory name and validates duplicates and overload code consistency.
- Opt in with `[GenerateErrorCatalog]` from `ResulTus.SourceGenerators` to expose `Errors.ErrorCatalog.Entries` and `TryGet`; each catalog is scoped, ordered, and has code/type only. Do not copy message templates or parameter values into metadata.
- Use `[ResultErrors]` factories instead of inline `Error.Validation`/`NotFound`/etc. calls in application code where analyzer `RESULT009` expects a generated factory.

## Decision Gates

| Situation | Rule |
| --- | --- |
| Declare error family | `[ResultErrors]` on a `static partial class` (or partial type) |
| Declare one factory | `[ErrorFactory("CODE", ErrorType.X, "message {param}")]` on `static partial Error Method(...)` |
| No message | Pass `null` as template |
| Use code constant | `Errors.MethodCode` generated constant |
| `RESULTGEN001` | Fix partial type/static partial method/return type/no `out`/non-None category |
| `RESULTGEN002` | Fix template placeholder names or balanced braces |
| `RESULTGEN003` | Deduplicate error codes in one `[ResultErrors]` type |
| `RESULTGEN004` | Keep overloads of one factory name on the same code |
| `RESULTGEN005` | Align error categories for same-code catalog overloads |
| `RESULTGEN006` | Use a valid partial ResultErrors factory and reserve the ErrorCatalog name |

## Execution Steps

1. Put `[ResultErrors]` on a `partial` type and mark enclosing types `partial`.
2. Add `static partial Error` methods with `[ErrorFactory]`.
3. Use parameter names in message templates; escape literal braces.
4. Build and resolve `RESULTGEN` diagnostics.
5. Call the generated factory method and use generated `...Code` constants for comparisons.

## Output Contract

Return a valid `[ResultErrors]` declaration and factory call, with exact diagnostics fixed and no `ErrorType.None` factories or inline error construction where generated factories are expected.

## References

No additional local files; this skill is self-contained.
