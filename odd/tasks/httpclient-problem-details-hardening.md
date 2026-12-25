# HTTP client ProblemDetails hardening

Objective: eliminate duplicate top-level member ambiguity and bound parsing/typed send error-body memory.
Branch: `fix/httpclient-problem-details-117-118`. Delivery: one coherent PR, additive overloads, no merge or release.
Test runner: `dotnet test tests/ResulTus.HttpClient.Tests/ResulTus.HttpClient.Tests.csproj -c Release`, full Release CI including ApiCompat.

## Specs

Owner request: "Sigue con el resto de issues y pr que están en el chat de ResulTus" — issues #117 and #118.

- **S1** — #117: "All standard members have explicit duplicate tests. A rejected body preserves HTTP 409, StatusError, a null problem and the parsing exception."
- **S2** — #117: "Exercise raw, ambient options and source-generated metadata overloads without real network access." Keep valid extensions, case-sensitive decoded member identity and nested JSON semantics.
- **S3** — #118: "A bounded path never materializes the entire oversized document. Document any necessary read-ahead and demonstrate it with the counting stream." Existing signatures remain available; use a per-call byte budget and a conservative default.
- **S4** — #118: "Oversize behavior preserves the real HTTP status and provides a stable diagnostic without copying body contents." Preserve caller cancellation, raw ownership and owned response disposal; cover both typed send paths and transport/timeout after headers.
- **S5** — #118: "Cover metadata and ambient paths, concurrent calls, configuration validation and compatibility of existing signatures. Record memory evidence before choosing a default." Add regressions, API snapshot, package changelog and document the owned and caller-supplied buffering boundary.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S2 | inline | passed locally; full CI pending | this commit |
| T2 | S3–S5 | inline | passed locally; full CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Sigue con el resto de issues y pr que están en el chat de ResulTus

### L2 — baseline contract

The initial HttpClient integration specifies caller ownership of supplied responses, typed send ownership of its own response, exact status preservation, propagation of caller cancellation and transport/timeout classification. Existing #88 rejects duplicate extension member names; apply the same malformed-envelope decision to all decoded top-level member names. Nested extension objects are still opaque JSON.

### L3 — reproduced and measured

On the isolated .NET SDK 11.0.100 / net11.0 Release checkout of the base commit, all 17 added
duplicate-standard-name cases failed: they returned a populated document instead of null. The fixed
reader rejects every decoded duplicate (including escaped equivalents and null/equal values), while
case-distinct names and duplicates nested inside an opaque extension object remain valid.

A synthetic C# console probe used a nonseekable stream with no advertised length, containing a JSON
object with a nested string extension. It warmed the parser with a small problem, allocated the
input outside the operation, then recorded actual bytes read, the change in
`GC.GetTotalAllocatedBytes(precise: true)` and the process peak working set before/after one read.
Runs used fresh processes on the same local SDK and checkout; process working set is a coarse peak
proxy, not an isolated heap peak or a production performance claim.

| Input | Base bytes read | Base allocated bytes | Base peak working set before → after | Fixed bytes read | Fixed allocated bytes | Fixed peak working set before → after |
| --- | ---: | ---: | --- | ---: | ---: | --- |
| 65,536 B | 65,536 | 394,536 | 33,759,232 → 34,357,248 | 65,536 | 263,536 | 33,730,560 → 34,148,352 |
| 4,194,304 B | 4,194,304 | 29,364,696 | 54,358,016 → 71,548,928 | 1,179,648 | 2,100,768 | 54,235,136 → 56,897,536 |

The final reader starts with an empty buffer and grows only as needed instead of preallocating
8 KiB for a tiny document; the fixed column reflects the rerun after this refinement.
The small input parsed on both versions. The oversized input was parsed in full by the baseline;
the fixed reader rejected it without allocating/decoding its full body. The 131,072 B beyond the
1 MiB input budget came from one BCL stream-copy read-ahead chunk. The parser buffer refuses that
write before copying it. The 1 MiB default leaves substantial room for realistic validation payloads
while bounding retained parsing input; the additive per-call overloads permit a different positive
budget. This is a conservative compatibility decision, not a measured traffic distribution.

### L4 — implementation and verification

Retain public signatures and use trailing required budget overloads to avoid ambiguity with existing
default-literal cancellation calls. `HttpContent.CopyToAsync` sends data to a capped destination;
unlike the default `ReadAsStreamAsync` implementation, it need not first buffer custom content that
only implements serialization. A trusted source can have already buffered content or read ahead;
the adapter cannot undo those allocations. Typed sends use headers-only completion together with a
linked deadline spanning the body read. They own the response and dispose it in the existing scope;
raw sends keep normal HttpClient buffering and hand the response to the caller. Body I/O failures
remain transport failures; caller cancellation remains control flow.

Local Release net11.0 HttpClient tests: 113/113 passed (92.48% module line coverage), including 17 former duplicate regressions.
Coverage includes known/absent/dishonest lengths, just-below/at/above budgets, large nested data,
unknown-length StreamContent and serialization-only custom content, exact status/fixed diagnostics,
all five conversion routes, valid success/malformed/non-problem/early EOF, per-call concurrency,
cancellation mid-read, typed post-header timeout and body transport errors, and disposal boundaries.
The official ApiSnapshot generator was built in Release for net10.0 and run under the available
.NET 11 runtime with major roll-forward; its write/check succeeded for all 19 assemblies and
the only diff is the five additive HttpClient signatures. The final implementation also preserves
the client's existing `MaxResponseContentBufferSize` limit on successful bodies and applies a
stricter client limit to typed problem bodies. The additional five regression cases pin these
protections; no successful-body size protection is lost due to headers-only completion.

Full four-framework CI and package validation are pending PR verification; no release attempted.
