---
name: resultus-analyzers
description: "Trigger: ResulTus.Analyzers, RESULT001, RESULT002, RESULT009, RESULT010, result analyzer warning. Fix or configure build-time result diagnostics."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when a build reports a `RESULT001`-`RESULT010` diagnostic, when configuring analyzer severity/suppressions, or when deciding whether a result usage is deliberate.

## Hard Rules

- Use the stock .NET 11 SDK (`11.0.x`, Roslyn 5.12 or later), even when the application targets .NET 8–10; older stock compilers skip the versioned analyzer asset. Check `dotnet --version` before diagnosing missing generation or diagnostics.
- The analyzer package is standalone and adds no runtime dependency; diagnostics are identified by `RESULT001`-`RESULT010` and configured per id (for example `dotnet_diagnostic.RESULT001.severity = error`).
- `RESULT010` (info): a result-producing invocation or await initializes a local that is provably unread or immediately overwritten; preserve a genuine consumption, or explicitly discard. Uncertain control flow and captured locals are excluded.
- `RESULT001` (warning): a result expression statement is dropped without reading the outcome. Assigning, `_ =` discard, returning or passing it explicitly is deliberate.
- `RESULT002` (warning): `GetValueOrDefault()` with no argument is read while the receiver is never checked by `IsSuccess`, `IsFailure`, `TryGetValue`, `Match`, `GetValueOr` or `Deconstruct` in the enclosing member.
- `RESULT003` (warning): result deconstruction discards the last element (the error) with `_`.
- `RESULT004` (info): `Bind` lambda only wraps the value back with `Success`; use `Map` when semantically equivalent. A compatible IDE offers a conservative fix only for proven shared-error value-to-value calls; no action means manual review, not automatic rewriting.
- `RESULT005` (warning): `ToResult()` called on a receiver that is already a result, nesting results.
- `RESULT006` (warning): `Ensure` predicate is a constant-returning lambda.
- `RESULT007` (warning): an unawaited `Task<Result<...>>`/`ValueTask<Result<...>>` expression statement is dropped.
- `RESULT008` (warning): an awaited result is discarded as a whole statement; assign, return, pass, test or explicitly `_ = await`.
- `RESULT009` (warning): an inline code-carrying `Error` factory is called in consumer code; use a generated `[ResultErrors]` factory instead. `Error.FromException`/`Error.None` do not report.
- Do not silence a real lost-outcome warning globally; make the outcome deliberate or fix the code. Use per-id severity configuration only for an intentional policy.

## Decision Gates

| Diagnostic | Preferred fix |
| --- | --- |
| `RESULT001` / `RESULT007` | Assign, return, pass or explicitly discard the result/task |
| `RESULT002` | Check the outcome before reading a default |
| `RESULT003` | Destructure the error or use `Match`/`TryGetValue` |
| `RESULT004` | Use the safe IDE fix when offered, otherwise verify type inference and equivalent semantics before replacing `Bind` with `Map` |
| `RESULT005` | Remove redundant `ToResult` on a result |
| `RESULT006` | Make `Ensure` depend on the value or remove constant guard |
| `RESULT008` | Capture/return/check awaited result or `_ = await` deliberately |
| `RESULT009` | Create/use a generated `[ResultErrors]` factory |

## Execution Steps

1. Read the diagnostic id and the exact reported expression.
2. Decide whether the outcome is intentionally ignored; if not, fix the flow or error creation.
3. If intentional, make discarding explicit with `_ =`/`Match`/logging as appropriate.
4. Configure severity per id only when the project policy requires it; avoid broad no-warn.
5. Keep error codes in generated factories rather than inline `Error.*` construction.

## Output Contract

Return the corrected usage or per-id configuration, naming the diagnostic and explaining why the outcome is now observed or deliberately discarded.

## References

No additional local files; this skill is self-contained.
