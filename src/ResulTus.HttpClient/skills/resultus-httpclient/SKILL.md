---
name: resultus-httpclient
description: "Trigger: ResulTus.HttpClient, SendResultAsync, DownloadResultAsync, ToResultAsync, HttpClientError, HttpProblemDetails. Turn HTTP responses into ResulTus results."
license: MIT
metadata:
  author: "sergteje"
  version: "1.0"
---

## Activation Contract

Use this skill when calling HTTP APIs with `HttpClient` and returning `Result<HttpResponseMessage, HttpClientError>` or `Result<TSuccess, HttpClientError>`, or when inspecting transport, timeout, status and body failures.

## Hard Rules

- `HttpClientError` is a sealed class that always represents a failure with `Kind`, `Status`, `ProblemDetails` and optional `Exception`; do not collapse it into core `Error`.
- Failure kinds are closed: `Transport`, `Timeout`, `StatusError`, `InvalidResponse`. Caller cancellation (`OperationCanceledException`) propagates and is never a failure kind.
- Raw `SendResultAsync` returns `HttpResponseMessage` and transfers ownership to the caller; dispose it. Raw form treats any received response, including non-2xx, as success ("a response arrived").
- Typed `SendResultAsync`/`ToResultAsync` deserialize a 2xx JSON body. `SendResultAsync` disposes the response after consuming it; `ToResultAsync` never disposes a response handed to it.
- Non-2xx is `StatusError` carrying parsed `HttpProblemDetails` when present; malformed 2xx JSON is `InvalidResponse`. Duplicate decoded top-level problem names are malformed, using ordinal case-sensitive comparison.
- ProblemDetails defaults to a 1 MiB byte budget. An oversized problem keeps the HTTP status, null details and a size-limit `JsonException`; no body text is copied into that error. Use the final required `maximumProblemDetailsBytes` after the cancellation token to change the budget for a single call.
- Typed sends stream after headers with a client timeout spanning the body read. Raw sends retain BCL buffering; a conversion cannot undo prior buffering. The budget limits problem JSON, not successful values; typed success keeps the caller's separate `MaxResponseContentBufferSize` protection, and typed problem reads honor a stricter client cap.
- `DownloadResultAsync(request, destination, maximumBodyBytes, ct)` streams a 2xx body into the caller-owned writable destination and returns its byte count. The actual content stream byte limit allows zero, ignores Content-Length and never writes the first excess byte; it returns `InvalidResponse` with `InvalidDataException` on overflow. The response owns its source stream. The caller owns the destination, which is not flushed/disposed; partial writes remain on failure or cancellation. The timeout covers streaming; custom content may internally buffer.
- The package performs no retries and no policy; use `ResulTus.Resilience` or caller policy for retries when needed.
- For Native AOT or trimming use `SendResultAsync(request, jsonTypeInfo, ct)` or `ToResultAsync(jsonTypeInfo, ct)` with source-generated `JsonTypeInfo<T>`; do not rely on reflection-based options overloads.

## Decision Gates

| Need | Call |
| --- | --- |
| Inspect status/headers/body manually | `client.SendResultAsync(request)`; dispose the response |
| Bounded binary download to a caller-owned stream | `client.DownloadResultAsync(request, destination, maximumBodyBytes, ct)` |
| Typed body from a new request | `client.SendResultAsync(request, jsonTypeInfo, ct)` |
| Typed body from an existing response | `response.ToResultAsync(jsonTypeInfo, ct)`; caller owns disposal |
| Runtime options serialization | `SendResultAsync<TSuccess>(request, options, ct)` / `ToResultAsync<TSuccess>(options, ct)` |
| Construct/test errors | `HttpClientError.Transport`, `Timeout`, `StatusError`, `InvalidResponse` |
| Retry policy | Compose with `ResulTus.Resilience`; no built-in retries |

## Execution Steps

1. Choose raw, typed or bounded download form; choose source-generated `JsonTypeInfo` when AOT/trimming matters.
2. Create a fresh `HttpRequestMessage` per call; reuse the `HttpClient` unless creation is required.
3. Await the result and branch with `Match`/`TryGetValue`; inspect `Kind` for failures.
4. Dispose the raw response; do not dispose a response passed to `ToResultAsync` inside the conversion.
5. Map `StatusError`/`ProblemDetails` to caller decisions; keep cancellation propagating.

## Output Contract

Return code with correct ownership/disposal, the right raw, typed or download overload and explicit failure-kind handling, noting cancellation and no-retry behavior.

## References

No additional local files; this skill is self-contained.
