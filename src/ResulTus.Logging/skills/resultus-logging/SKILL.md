---
name: resultus-logging
description: "Trigger: ResulTus.Logging, LogFailure, LogSuccess, LogAll, structured result log. Log ResulTus outcomes with structured fields."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when logging `Result`, `Result<T>`, `Result<TSuccess, TError>` or their `Task`/`ValueTask` sources through `Microsoft.Extensions.Logging`, especially when structured fields must be preserved.

## Hard Rules

- Use `ResulTus.Logging` verbs: `LogSuccess` (Debug, success only), `LogFailure`/`LogError` (Error, failure only), `LogWarning` (Warning, failure only), `LogInformation` (Information, failure only), `LogAll` (Debug on success / Error on failure once) and `LogAll(levelSelector)`.
- A verb that does not describe the outcome writes nothing; do not log both success and failure for one outcome.
- Structured fields are fixed: `ResultType`, `IsSuccess`, and on failure `ErrorType`, `ErrorCode` and `ErrorMessage` (omitted when absent); never rely on parsing rendered text.
- The optional message argument only replaces rendered plain text; it does not change structured fields.
- Disabled log levels are checked before building anything; keep logging calls off hot paths when levels are disabled.
- Typed `Result<TSuccess, TError>` verbs take an extra `Func<TError, Error>` projector; it runs only on failure.
- Async verbs (`...Async` over `Task`, `...ValueTaskAsync` over `ValueTask`) await once and return the same result; do not await the result separately and lose the log.
- `IResultOutcome` supports logging when the success type is unknown at compile time.

## Decision Gates

| Need | Method |
| --- | --- |
| Log only failures with severity by error category | `LogFailure`, `LogWarning`, `LogInformation` or `LogAll(error => ...)` |
| Log success at Debug and failure at Error once | `LogAll` |
| Log a generic/non-generic outcome | Verbs accepting `IResultOutcome` |
| Typed error without core `Error` | Pass `errorSelector` on the typed overload |
| Async source | `...Async` / `...ValueTaskAsync` variants |

## Execution Steps

1. Add `using ResulTus.Logging;` and the `ILogger` instance.
2. Choose the verb that matches the business event; use `LogAll` for one outcome log.
3. For typed results pass an `errorSelector` that produces `Error`.
4. Chain the logging call inside the result pipeline or await the async variant.
5. Check structured fields in tests rather than rendered messages.

## Output Contract

Return a logging call that writes once per outcome with the fixed structured fields, selects the level intentionally and returns the original result unchanged.

## References

No additional local files; this skill is self-contained.
