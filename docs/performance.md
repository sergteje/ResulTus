# Performance Charter

ResulTus exists to be the **fastest zero-allocation result type in .NET**. That is not a marketing line — it is an acceptance criterion. This document defines what "fastest" means in a way that can be measured, reviewed, and enforced.

> **North star:** ResulTus must not lose a single benchmark against any library in the comparison set.

---

## 1. Comparison set

| Library | Why it is here |
| --- | --- |
| [ZeroResult](https://www.nuget.org/packages/ZeroResult) | Closest design — `readonly record struct` result, but its `SingleError` error type is a **class**, so its failure path allocates unless the caller reuses a cached instance. The real adversary. |
| [ErrorOr](https://www.nuget.org/packages/ErrorOr) | Popular, allocation-free on success. |
| [CSharpFunctionalExtensions](https://www.nuget.org/packages/CSharpFunctionalExtensions) | Popular functional result type. |
| [FluentResults](https://www.nuget.org/packages/FluentResults) | Class-based reference point. Baseline for "what we must never become". |

## 2. Definition of victory

A benchmark row is judged on **mean time** and **allocation**. Three outcomes are possible:

| Outcome | Rule | Consequence |
| --- | --- | --- |
| **Win** | Strictly lowest mean, difference resolvable | Ship it |
| **Tie** | Within the noise floor of the lowest mean | Acceptable — counts as not losing |
| **Loss** | Slower than the lowest mean, outside the noise floor | **Defect.** Tracked, explained, or fixed |

### Noise floor

BenchmarkDotNet reports a 99.9% confidence interval. Below that threshold a difference is not a fact, it is a coin flip.

- Both means `< 1.0 ns` → **always a tie.** At sub-nanosecond scale the JIT has eliminated the work and the stopwatch is measuring its own loop overhead. Do not chase these.
- Either mean `>= 1.0 ns` → the gap is a candidate, but **only counts if the confidence intervals do not overlap AND the result reproduces in a second run**. Measured evidence (2026-10-27): a non-overlapping 33% gap in one run vanished in the next, on the same machine, SDK, and package. One run proves nothing.
- Secondary check: a `MultimodalDistribution` warning invalidates the row's mean until the bimodality is explained.
- Tertiary check: a row that collapses to `0.0000 ns` with `StdDev = 0` is **JIT elimination**, not a speedup. Report it as unmeasurable, never as a win.

### Allocation — hard rule, no tolerance

`0 B` on **both** the success and the failure path of every core operation. This is not a comparison, it is a floor. A competitor allocating where we allocate nothing is a marketing win; us allocating where a competitor does not is a defect.

### 2.1 Technique map — where each technique lives

The floor is earned by specific code, not by intent. This table is the index: when a change
touches one of these mechanisms, this is the row that has to keep holding.

| Technique | Where | Evidence it holds |
| --- | --- | --- |
| `readonly record struct` with the rich error stored inline | `src/ResulTus/` | `Error` 24 B, `Result<int>` 32 B, zero allocation on both paths (§4.2, Decision 001) |
| No exception, no boxing, no dictionary on the failure path | `src/ResulTus/`, `src/ResulTus.Extensions/` | §4 baseline; the columns that used to box were closed by B1 |
| `[MethodImpl(MethodImplOptions.AggressiveInlining)]` on the hot surface | `src/ResulTus/*.cs`, `src/ResulTus.Extensions/*.cs` | the wrapper stays inside the noise floor; the delegate is the only measurable cost left (§4.1, Finding 3) |
| `ArrayPool<T>` rented and returned on every exit path, with `clearOnReturn` | `src/ResulTus.Collections/ResultCollectionExtensions.cs`, `TypedResultCollectionExtensions.cs` | `Partition` 12,480 B → 4,048 B on both sources (§4.7) |
| `stackalloc` + `ReadOnlySpan<byte>` parsing instead of `Substring` | `src/ResulTus.Serialization/ErrorTypeJsonConverter.cs` | `stackalloc byte[12]`; `ErrorType` deserialization 40 B → 0 B (§4.8) |
| One allocation per output, never per element | the indexed `Sequence`/`Traverse`/`Partition` overloads | non-materializers 0 B; materializers allocate only their output array (§4.7) |
| Converter cached per `JsonSerializerOptions` | `src/ResulTus.Serialization/ResultJsonConverter.cs` | four rows faster with allocations unchanged (§4.8) |
| `ValueTask` overloads over `Task` | `src/ResulTus.Extensions/ResultAsyncExtensions.cs` | no extra `Task` object on a synchronously completing path |
| `sealed` on the classes that own a reference or a collection | `HttpClientError`, `HttpProblemDetails`, `ValidationErrors`, the analyzers, the converters | no virtual dispatch on the paths that touch them; the reason each one is a class at all is recorded in its XML doc |
| A sink in every benchmark row | `tests/ResulTus.Benchmarks/` | a class-typed error reported `0 B` until the sink existed (§4.6) |
| Generated closed pipeline with per-instance cached delegates | `src/ResulTus.Mediator.SourceGenerators/` | mediator dispatch: all four ResulTus rows 0 B, MediatR 224 B, Wolverine 432 B (Mediator dispatch section) |
| `MemoryDiagnoser` + the §2 noise floor before any verdict | this document, §5 | a single run is an anecdote, not a measurement (§4.1, Finding 4) |

**Deliberately absent, and why.**

- **`in` / `ref readonly` parameters on `Result<T>`** — the type is passed by value throughout
  `src/ResulTus.Extensions` and measures at tie level. `in` on a 32 B hot struct adds an
  indirection and can cost inlining; there is no measurement here that asks for it.
- **GC configuration** (`ServerGarbageCollection`, `GCLatencyMode`, `TryStartNoGCRegion`) — those
  are process-wide decisions of the consuming application. A library that sets them overrides its
  host. Nothing in this repository touches them.
- **`stackalloc` inside loops** — never. A stack allocation per iteration grows the frame by
  iteration count, which is how a small buffer becomes a `StackOverflowException`.

## 3. Fair comparison rule

Benchmarks must compare **equivalent semantics**. When a competitor's default type is structurally cheaper than ours, both readings are recorded:

- **As-used** — default type of each library, as a user would write it.
- **Fair** — same error payload richness on both sides.

A loss in *as-used* with a win in *fair* is a documentation task, not an engineering task. A loss in *fair* is an engineering task.

> Current example: ResulTus `Result<int>` is **32 B** — a 24-byte `Error` inline (code, message, type) plus the payload and a flag. ZeroResult's `Result<int, SingleError>` is **16 B**, but those 16 bytes hold a **reference to a class**, not an inline error: `SingleError` is a class. ErrorOr's 16 B holds a `List<Error>`, and `ErrorOr.Error` itself is 32 B. These are not the same type. The comparison is still valid, but the reason for a gap must be stated, never hand-waved.

### Strict JSON envelope comparison

The paired `StrictEnvelopeReadBenchmark.Compatible` / `StrictEnvelopeReadBenchmark.Strict`
rows measure equivalent successful **reads** (including deserialization of an ordinary failure
result). `SourceGenerated=false` uses the ambient factory; `true` uses generated metadata
and directly registered converters, including the nested result. Each pair gets the same UTF-8
buffer, warmed options and a result sink. Setup compares round-trip bytes, checks unchanged
writing and reports input byte counts.

The current fixtures have these UTF-8 sizes (not timing measurements):

| Scenario | Bytes | Shape |
| --- | ---: | --- |
| UnitSuccess | 18 | Unit success |
| UnitFailure | 78 | Unit failure |
| GenericSmall | 34 | String success |
| GenericMedium | 572 | 32-element array, discriminator last |
| GenericLarge | 17,436 | 1,024-element array |
| GenericFailure | 78 | Structured error, discriminator last |
| GenericNull | 31 | Successful null |
| Nested | 62 | Result of Result, outer discriminator last |
| TypedSuccess | 34 | String success |
| TypedFailure | 36 | String error, discriminator last |
| TypedNull | 31 | Typed successful null |

`StrictEnvelopeInvalidBenchmark` is separate: late duplicate (17,453 bytes), late unknown
(17,448 bytes), and contradictory payload (17,495 bytes) are accepted by the compatible reader
and rejected by the strict reader. Do not compare these as equivalent successful semantics.
The strict row includes the cost of raising and catching the JSON exception; no exception
work is timed in the ordinary read rows. Strict preflight is independently tested before
payload converters run.

Compile or validate fixtures without running a benchmark:

```bash
dotnet build tests/ResulTus.Benchmarks -c Release
dotnet run --project tests/ResulTus.Benchmarks -c Release --no-build -- --verify-strict-envelope-fixtures
```

Only after explicit maintainer authorization, run the focused rows on the repository's .NET 10
benchmark runtime:

```bash
dotnet run --project tests/ResulTus.Benchmarks -c Release -- --filter "*StrictEnvelopeReadBenchmark.*"
dotnet run --project tests/ResulTus.Benchmarks -c Release -- --filter "*StrictEnvelopeInvalidBenchmark.*"
```

Record commit, machine, OS, SDK/runtime, exact invocation, scenario/byte size, nesting,
metadata path, mean, error, standard deviation, paired ratio (ordinary reads only) and allocated
bytes/op from the BenchmarkDotNet reports. Reproduce differences under §2 before claiming a
regression. The 2026-12-30 measured observations and their limitations are recorded in the
[post-EVO campaign](#post-evo-campaign--measured-2026-12-30); no optimization is inferred.

## 4. Baseline

Machine: Windows, .NET SDK 10.0.403, `Release`, `DefaultJob`, `MemoryDiagnoser`.
Benchmarks: `tests/ResulTus.Benchmarks/`.

### Result creation — measured 2026-10-29

Post-B1: `Error` is 24 B and `Result<int>` is 32 B, zero allocation on both paths.

The `Gen0` column below is quoted from the same measured runs
(`BenchmarkDotNet.Artifacts/results/`…`report-github.md`, this machine): Gen 0 collections per
1,000 operations. Gen 1 and Gen 2 are absent from the benchmark reports because every measured
run recorded zero, which BenchmarkDotNet expresses by dropping the column — the absence is the
record, and a non-zero Gen 1/Gen 2 must be added the day a measured run shows one.

| Method | Mean | Gen0 | Allocated |
| --- | ---: | ---: | ---: |
| **ResulTus_Create_Success** | 0.0118 ns | - | **0 B** |
| **ResulTus_Create_Failure** | 0.0192 ns | - | **0 B** |
| ResulTus_Create_Implicit_From_Value | 0.0130 ns | - | 0 B |
| ResulTus_Create_Implicit_From_Error | 0.1153 ns | - | 0 B |
| ZeroResult_Create_Success | 0.0150 ns | - | 0 B |
| ZeroResult_Create_Failure | 0.3182 ns | - | 0 B |
| CSharpFunctionalExtensions_Create_Success | 2.2914 ns | - | 0 B |
| CSharpFunctionalExtensions_Create_Failure | 0.0544 ns | - | 0 B |
| ErrorOr_Create_Success | 0.1295 ns | - | 0 B |
| ErrorOr_Create_Failure | 11.6516 ns | 0.0210 | **88 B** |
| FluentResults_Create_Success | 18.7471 ns | 0.0268 | **112 B** |
| FluentResults_Create_Failure | 40.6202 ns | 0.0573 | **240 B** |

**Historical observation, not a latency verdict:** the near-zero creation means in this table cannot establish a speed ratio. The exact October local source is not retained here; the first repository revision of this fixture (`781bf11c`, 2026-11-08) used non-escaping local results, as did the released source before #401. The old failure speed ratios are retired. Nor does an unobservable zero-allocation row establish that creating a class-based error allocates nothing. See the [observable Core measurements](#post-evo-campaign--measured-2026-12-30) from #401 and the independently sunk unique-message failure measurements below. Changing the fixture is not a measured product regression.

### Result matching - measured 2026-10-29

`Gen0` is quoted from the same measured runs (creation table rules apply: Gen 1 and Gen 2 were
zero in every run and are therefore absent from the reports).

| Method | Mean | Gen0 | Allocated |
| --- | ---: | ---: | ---: |
| **ResulTus_Match_Success** | 0.9235 ns | - | **0 B** |
| **ResulTus_Match_Failure** | 1.3834 ns | - | **0 B** |
| ErrorOr_Match_Success | **0.7175 ns** | - | 0 B |
| ErrorOr_Match_Failure | **0.5482 ns** | - | 0 B |
| ZeroResult_Match_Success | 0.9391 ns | - | 0 B |
| ZeroResult_Match_Failure | **0.7818 ns** | - | 0 B |
| CSharpFunctionalExtensions_Match_Success | 1.9599 ns | - | 0 B |
| CSharpFunctionalExtensions_Match_Failure | 1.8911 ns | - | 0 B |
| FluentResults_Match_Success | 21.4166 ns | 0.0229 | **96 B** |
| FluentResults_Match_Failure | 19.0831 ns | 0.0210 | **88 B** |

**Verdict:** the settled wins are structural, not nanosecond-sized.

- **CSharpFunctionalExtensions** — **2.1x / 1.4x** faster (success / failure).
- **FluentResults** — **23x / 14x** faster, and it allocates 96 B / 88 B while we allocate nothing.
- **ZeroResult — tie on success, loss on failure.** `0.9235 vs 0.9391` success is a tie. `1.3834 vs 0.7818` failure is **1.8x slower**, and it is **not reproducible**: the 2026-10-27 run measured our own failure path at `0.9095 ns`, a 52% swing across runs on the same machine, SDK and package set. §4.1, Finding 4 applies: this hardware cannot resolve it, and one run is an anecdote. Do not publish a failure-path verdict until a repeat agrees.
- **ErrorOr — still contested.** `0.7175` versus our `0.9235` on success and `0.5482` versus `1.3834` on failure. ErrorOr has now been faster in every run, which is more consistent than the 2026-10-27 picture, but the magnitude swung from 33% to 250% on the failure path, so the number is unstable. Treat it as *unresolved with ErrorOr ahead*, not as a documented loss.

### 4.1 Spike — struct size and delegate dispatch (2026-10-27)

Self-contained experiment replicating the layouts, plus a real `ErrorOr` and `ZeroResult` baseline in the same process.

| Variant | Mean | Error | Struct |
| --- | ---: | ---: | ---: |
| Rich `Error` + delegate (success) | 1.2014 ns | ±0.0623 | **40 B** |
| Rich `Error` + delegate (failure) | 1.1310 ns | ±0.0604 | 40 B |
| Tiny `Error` + delegate (success) | 1.0064 ns | ±0.0458 | **16 B** |
| Tiny `Error` + delegate (failure) | 1.0271 ns | ±0.0211 | 16 B |
| Rich `Error` + static dispatch (success) | **0.0000 ns** | 0 | 40 B |
| Rich `Error` + static dispatch (failure) | 0.0079 ns | ±0.0073 | 40 B |
| Rich `Error` + `TryGetValue` branch (success) | **0.0000 ns** | 0 | 40 B |
| ZeroResult (success) | 1.0167 ns | ±0.0513 | 16 B |
| ZeroResult (failure) | 1.0798 ns | ±0.0431 | 16 B |
| ErrorOr (success) | 1.0743 ns | ±0.0346 | 16 B |
| ErrorOr (failure) | 0.8432 ns | ±0.0526 | 16 B |

**Finding 1 — `[StructLayout(Pack = 1)]` is a no-op on `Error`.**

Measured managed sizes: `Error` = **32 B**, `Result<int>` = **40 B**. Not 25 and 30.

`Error` holds three reference fields (`_code`, `_message`, `_metadata`). The GC requires object references to stay pointer-aligned, so the runtime relaxes `Pack = 1` and realigns. Measured proof: a rich-`Error` result is **40 B both with `Pack = 1` and with natural alignment**. The attribute does nothing here. The earlier "25 B / 30 B" figures were layout arithmetic, never the actual managed size.

**Finding 2 — struct size costs ~0.2 ns, at the edge of measurability.**

40 B → 16 B takes success from `1.2014` to `1.0064` ns. CIs do not overlap, so the effect is real in direction, but ~0.2 ns is the same order as the run-to-run variance below.

**Finding 3 — the delegate *is* the entire measurable cost of `Match`.**

Both delegate-free variants collapsed to `0.0000 ns` with `StdDev = 0`. Without a `Func<>` barrier the JIT proves the result constant and hoists the whole operation out of the loop. This proves the indirect call is what `Match` costs — but it also means the delegate-free variants **cannot be measured**; the number is an artifact, not a speedup. Option C (a static-dispatch `Match` API) is therefore unjustifiable on performance grounds.

**Finding 4 — the Match numbers do not reproduce across runs.**

| Row | Run B (21:15) | Spike (22:19) | Delta |
| --- | ---: | ---: | ---: |
| `ErrorOr_Match_Success` | 0.6694 ns | 1.0743 ns | **+60%** |
| `ResulTus_Match_Success` | 0.9879 ns | 1.2014 ns | +22% |

Same machine, same SDK 10.0.403, same `DefaultJob`, same `ErrorOr` package. The spread between runs (0.2–0.4 ns) **exceeds the effect being measured** (0.2 ns). This hardware — an i7-6700, 4 physical cores, `StdDev` of 0.16 ns on a 1.2 ns mean — cannot resolve fractional-nanosecond differences in `Match`. Any Match verdict at this scale is noise until proven otherwise.

**Consequence:** the `Match` column is a **tie across all 16-byte competitors** on this hardware. The reproducible facts are the allocation results and the struct sizes.

### 4.2 Struct size is a design problem, not a `Match` problem — resolved 2026-10-28

`Result<int>` was **40 B** because of `Error`'s 32-byte inline payload. Decision 001 closed it.

The owner chose **zero heap allocation on both paths as the hard contract promise**, which mathematically rules out the 16-byte layout: reaching 16 B requires the error behind a single reference, and building that reference allocates on the failure path. Zero allocation requires the error stored inline, which floors the type at 32 B. The two goals cannot coexist in one type, and the contract picked allocation.

The chosen option was **B1**: remove the untyped `Metadata` dictionary from `Error` (32 B → **24 B**), taking `Result<int>` from 40 B to **32 B** with zero allocation on both paths preserved. 32 B puts exactly two results in a 64-byte cache line with no straddling.

The 16-byte-and-zero-allocation combination lives in the **generic tier**, which measures **13 B** with an 8-byte struct error — tighter than every competitor's 16 B. **No competitor combines 16 B with an inline error:** `ZeroResult` reaches 16 B by putting a *class* behind a reference, `ErrorOr` by putting a `List<Error>` behind one, and `CSharpFunctionalExtensions.Result<int>` by putting its error behind one. Measured 2026-10-29:

| Element type | Kind | `SizeOf` | Array stride |
| --- | --- | ---: | ---: |
| `ResulTus.Result<int>` | struct | 32 | 32 |
| `ResulTus.Error` | struct | 24 | 24 |
| `ResulTus.Result<int, EightByteError>` | struct | **13** | 13 |
| `ErrorOr.ErrorOr<int>` | struct | 16 | 16 |
| `ErrorOr.Error` | struct | 32 | 32 |
| `ZeroResult.Result<int, SingleError>` | struct | 16 | 16 |
| `ZeroResult.Errors.SingleError` | **class** | 8 | 8 |
| `FluentResults.Result<int>` | **class** | 8 | 8 |
| `CSharpFunctionalExtensions.Result<int>` | struct | 16 | 16 |

That table is the honest form of the size claim: we are the only one that keeps a **rich error inline**, and the price is 32 B against their 16.

### 4.3 Array traversal — 32 B versus 40 B, measured 2026-10-28

Self-contained spike, throwaway replicas, BenchmarkDotNet 0.15.8, `Release`, Intel i7-6700, .NET 10.0.14.

| N | Array size 32 B / 40 B | 32 B ns/elem | 40 B ns/elem | Ratio 40/32 | Established? |
| ---: | --- | ---: | ---: | ---: | --- |
| 5 000 | 156 KiB / 195 KiB — both fit L2 | 0.7251–0.7376 | 0.7242–0.7598 | 0.982 / 1.048 | **No** — straddles 1.0 |
| 7 000 | 219 KiB / **273 KiB** — 40 B crosses 256 KiB L2 | 0.7113–0.7479 | 0.7420–0.7707 | **1.023–1.043, mean 1.035** | **Yes, marginally** — 5/5 suites same sign |
| 10 000 | 312 KiB / 391 KiB — both exceed L2 | 0.7779–0.8409 | 0.8218–0.8356 | 1.056 / 0.994 | **No** — bimodal |

**The 25% cache-line prediction was correct as traffic and wrong as time.** 40 B does fetch 1.25x more lines (1.6 elements per line versus 2.0, half of them straddling). But at ~0.74 ns/element the loop is issue-limited on the load–compare–add chain, and the hardware prefetcher absorbs the extra lines ahead of demand. The measured effect is **~3.5%, at the L2 boundary only** — roughly 1.5σ in a single run, trustworthy only because five independent suites agreed in sign.

**Verdict: the 8 bytes are a design win, not a performance win.** Do not quote 25%, and do not sell 32 B as a performance feature. The case for B1 rests on removing an `object?`-based dictionary from a library whose charter is zero allocation — that dictionary boxes value types, which is an allocation hole on the failure path.

### 4.4 Array traversal against competitors — measured 2026-10-29

`ArrayTraversalBenchmark`, `DefaultJob`, one fully populated array per row, checksum verified in `Setup` so every library does the same useful work. Success path, ns per whole array:

| N | ResulTus 32 B | ErrorOr 16 B | ZeroResult 16 B | CSharpFunctionalExtensions 16 B | FluentResults 8 B (class) |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1 000 | 804.9 | **644.4** | **551.6** | **546.7** | 20,806.2 — 96 KB allocated |
| 7 000 | 5,711.2 | **4,239.4** | **4,506.9** | **4,221.4** | 159,103.7 — 672 KB allocated |
| 10 000 | 8,886.7 | **6,526.1** | **6,178.2** | **6,338.7** | 250,669.9 — 960 KB allocated |

Failure path (ResulTus counts failures, the others likewise; FluentResults has no equivalent row):

| N | ResulTus 32 B | ErrorOr 16 B | ZeroResult 16 B |
| ---: | ---: | ---: | ---: |
| 1 000 | 629.0 | **585.0** | **547.9** |
| 7 000 | 4,574.8 | **3,983.0** | **3,979.4** |
| 10 000 | 6,848.1 | **5,968.0** | **5,441.7** |

**Verdict: a documented structural loss, not a mystery.** On the success path we are **1.25x–1.47x slower per element** than every 16-byte competitor, and the ordering is stable across all three sizes. The cause is the layout, and §4.3 already proved the mechanism: at 32 B only two elements fit a 64-byte cache line, against four at 16 B, so the loop issues roughly twice as many line requests for the same array. That is the deliberate price of keeping a rich `Error` inline — the same 32 B that buys 0 B on both paths.

Two things this run does **not** say. It does not contradict §4.3: the 32-vs-40 comparison measured the effect of 8 bytes at the L2 boundary, and it stays true. And it does not make the failure path equally bad: there we are only **1.08x–1.26x** slower, because the failure loop touches one flag per element and never reads the error payload.

FluentResults is the exception that proves the point: at 8 B per element it should be the fastest, and it is **25x–28x slower**, because each element is a heap object it also allocates by the kilobyte.

> Run note: these rows come from the 2026-10-29 run. The four classes were measured by two sequential processes (traversal finished 12:52, creation/match/allocation 13:04–13:17); no benchmark process overlapped another. A benchmark host from an earlier attempt was found hung on a closed output pipe and terminated before this measurement — it never ran concurrently with a recorded run, but it is why the Release binaries had to be released before rebuilding.

### 4.5 Generic tier — packed 13 B versus aligned 16 B, measured 2026-10-29

`GenericTierTraversalBenchmark` measures one build, so the same code was built twice: with `[StructLayout(Pack = 1)]` on `Result<TSuccess, TError>` (13 B stride) and without it (16 B aligned). Two full runs per layout, `DefaultJob`, machine idle, layout confirmed by `Unsafe.SizeOf` in each run (`13/13` versus `16/16`).

| Method | N | Packed 13 B | Aligned 16 B | Aligned vs packed |
| --- | ---: | ---: | ---: | ---: |
| Success | 1 000 | 616.4 / 618.3 ns | 601.2 / 602.4 ns | **−2.5%** |
| Failure | 1 000 | 578.4 / 586.5 ns | 594.2 / 588.5 ns | +1.5% |
| Success | 7 000 | 4 946.1 / 4 902.5 ns | 5 079.5 / 5 265.1 ns | +5.0% |
| Failure | 7 000 | 3 993.1 / 4 088.4 ns | 4 104.8 / 4 183.0 ns | +2.6% |

**Verdict: no resolvable difference; the smaller stride wins.** The aligned build wins one cell out of four and loses the rest. The cell it wins hardest contains a within-layout spread of 3.6% (5 079.5 versus 5 265.1 on the same build), larger than the between-layout effect. The two cells that separate cleanly are both failure paths, and both favour 13 B. Nothing here is a performance argument for 13 B — it is the evidence that 16 B is not worth paying for, and 13 B keeps the only sub-16-byte result type in the comparison set. **The pack stays** (Decision 001).

### Allocation — measured 2026-10-29

| Method | Mean | Allocated |
| --- | ---: | ---: |
| Error_NotFound_Allocation | 0.0031 ns | 0 B |
| **ResulTus_Success_Allocation** | 0.0187 ns | **0 B** |
| **ResulTus_Failure_Allocation** | 0.0000 ns | **0 B** |
| ErrorOr_Success_Allocation | 0.0109 ns | 0 B |
| ZeroResult_Success_Allocation | 0.0000 ns | 0 B |
| ZeroResult_Failure_Allocation | 0.2633 ns | 0 B |
| FluentResults_Success_Allocation | 16.8744 ns | **112 B** |

**Historical observation, not a latency verdict:** several means collapsed to `0.0000 ns`; timing is unresolvable, not a faster operation or evidence of ties against every peer. A zero-allocation reading from a non-observable result is likewise insufficient on its own. The 2026-10-27 figure of `6.5x` remains retired. The independently sunk unique-message measurements below and the [observable Core measurements](#post-evo-campaign--measured-2026-12-30) from #401 provide the separate allocation evidence without relying on these near-zero means.

### Failure path from a unique message — measured 2026-11-06

Every row above reuses one pre-built error, so all of them answer only "build a result from an error that already exists". None of them can show what building the error itself costs, which is the whole question for a library whose competitor stores its error as a class. This section answers it: `FailurePathAllocationBenchmark` constructs the failure from a **distinct message on every invocation**, cycling a 1024-message pool materialized in `GlobalSetup`. The pool is built once, so the message string is paid identically by every row and excluded from the comparison, and no library can serve the call from a cache.

Each result is stored in a per-library instance field and read back in `GlobalCleanup`. Without that store the JIT proves the error never escapes and stack-allocates it: the first version of this benchmark reported `0 B` for `ZeroResult`, whose `SingleError` is a class, while a standalone probe measured 32 B per call in both Debug and Release. The sink is what makes the row honest, and it is why this table's nanoseconds are **not** comparable to the creation rows above — every row here pays a field store those rows do not.

Measured 2026-11-06, Intel Core i7-6700, .NET SDK 10.0.403, BenchmarkDotNet 0.15.8, `DefaultJob`, two consecutive runs:

| Method | Mean run A | Mean run B | Allocated | Ratio |
| --- | ---: | ---: | ---: | ---: |
| **ResulTus_Failure_Unique_Message** | 2.807 ns | 2.830 ns | **0 B** | 1.00 |
| ErrorOr_Failure_Unique_Message | 15.159 ns | 14.955 ns | **88 B** | 5.3x |
| ZeroResult_Failure_Unique_Message | 8.859 ns | 8.268 ns | **32 B** | 3.0x |
| FluentResults_Failure_Unique_Message | 50.266 ns | 51.690 ns | **272 B** | 18x |
| CSharpFunctionalExtensions_Failure_Unique_Message | 3.033 ns | 3.053 ns | **0 B** | 1.08x |

**Verdict: ResulTus wins on allocation against three of four and ties the fourth.** `ZeroResult` allocates a 32 B `SingleError` class, `ErrorOr` an 88 B `List<Error>`, and `FluentResults` 272 B spread across its result object, its reason list and its error. **`CSharpFunctionalExtensions` allocates nothing**, because its error is a plain `string` — the message the caller had already built. That is a real tie on this axis, not a measurement artifact, and it corrects the pre-2026-11-06 assumption in §7 that every competitor pays one object per failure.

The time column separates from `CSharpFunctionalExtensions` by 8% (2.81–2.83 ns against 3.03–3.05 ns), which is only 0.22 ns. By the §2 rule it counts — the confidence intervals do not overlap in either run and the sign reproduces — but the margin is small enough that it should be read as "we are not behind", not as a selling point. Against the other three the win is 3.0x–18x and stable across both runs.

**Fair-comparison note (§3).** `CSharpFunctionalExtensions.Result<T>` can hold a message and nothing else: no code, no category. ResulTus carries `Code`, `Message` and `Type` inline for the same 0 B, so this is not a comparison of equal payloads — it is the as-used reading, and ResulTus wins it on payload at equal allocation.

**Two measurement traps, recorded so they are not repeated.**

- **A consumer can allocate on a competitor's behalf.** `FluentResults.Result.IsFailed` is not a field: it derives from `Errors`, which runs `Reasons.OfType<IError>().ToList()` on every access. Consuming the result through `IsFailed` added 88 B to this row and `Errors` added 176 B — 448 B total in the first version, all of it the benchmark's cost rather than the library's. The row now reads `Reasons.Count`, which is a stored list, and lands on the 272 B that a standalone probe measures for `Result.Fail<int>(message)` alone.
- **A `0 B` row for a class-typed error is not evidence of anything until the sink exists.** See above: `ZeroResult` reported `0 B` with no sink and 32 B with one, on the same hardware and SDK.

### Collections — array versus list at N = 1,000 — measured 2026-11-06

`CollectionOperationBenchmark` measures six operations over fully successful inputs, using the same 1,000 elements for each row. Each benchmark stores its result in an instance sink that `GlobalCleanup` reads. BenchmarkDotNet runs each parameter case in its own process, so cleanup tolerates the other five sinks remaining at their default values.

BenchmarkDotNet 0.15.8, `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14. One complete run:

| Method | Source | Mean | Allocated |
| --- | --- | ---: | ---: |
| Sequence | Array | 4.121 μs | 4,056 B |
| Traverse | Array | 2.060 μs | 4,024 B |
| Fold | Array | 1.128 μs | 0 B |
| FirstFailure | Array | 863.2 ns | 0 B |
| Partition | Array | 3.095 μs | 12,480 B |
| Combine (unit `Result`) | Array | 845.5 ns | 0 B |
| Sequence | List | 7.800 μs | 4,088 B |
| Traverse | List | 3.574 μs | 4,064 B |
| Fold | List | 1.566 μs | 0 B |
| FirstFailure | List | 1.155 μs | 0 B |
| Partition | List | 3.326 μs | 12,480 B |
| Combine (unit `Result`) | List | 1.221 μs | 0 B |

**Readout:** `Fold`, `FirstFailure` and unit `Combine` allocate nothing for either source. `List<T>` is slower than `T[]` in all six rows; this is consistent with the interface-enumerator overhead, but the single run is descriptive rather than a claim about a precise ratio. `Partition` allocates the two output arrays plus its growing lists. `Combine` in this table is the element-wise unit-result operation measured during P0. The binary value-bearing overload was added later, in P2/T1, and is not a row here: it returns a struct, so its zero-allocation floor on the success and both failure paths is pinned by tests in `tests/ResulTus.Extensions.Tests/CombineContractTests.cs` rather than by a benchmark.

**Scope:** one size only, as requested. The per-call allocations are not a scaling experiment; deterministic allocation tests in P1 cover the collection-size question.

#### P1/T3 — array and read-only-list overloads — remeasured 2026-11-06

The new indexed overloads were measured with the same BenchmarkDotNet 0.15.8 `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14. One complete run produced 14 rows, including an explicit `TraverseEnumerable` control that forces the unchanged `IEnumerable<T>` path.

| Method | Source | P0 mean / allocated | P1/T3 mean / allocated |
| --- | --- | ---: | ---: |
| Sequence | Array | 4.121 μs / 4,056 B | 1.289 μs / 4,024 B |
| Traverse | Array | 2.060 μs / 4,024 B | 7.447 μs / 4,024 B |
| Fold | Array | 1.128 μs / 0 B | 833.8 ns / 0 B |
| FirstFailure | Array | 863.2 ns / 0 B | 668.9 ns / 0 B |
| Partition | Array | 3.095 μs / 12,480 B | 2.858 μs / 12,480 B |
| Combine (unit `Result`) | Array | 845.5 ns / 0 B | 867.5 ns / 0 B |
| Sequence | List | 7.800 μs / 4,088 B | 1.824 μs / 4,024 B |
| Traverse | List | 3.574 μs / 4,064 B | 1.342 μs / 4,024 B |
| Fold | List | 1.566 μs / 0 B | 1.527 μs / 0 B |
| FirstFailure | List | 1.155 μs / 0 B | 1.184 μs / 0 B |
| Partition | List | 3.326 μs / 12,480 B | 3.150 μs / 12,480 B |
| Combine (unit `Result`) | List | 1.221 μs / 0 B | 1.161 μs / 0 B |
| TraverseEnumerable control | Array | — | 3.055 μs / 4,056 B |
| TraverseEnumerable control | List | — | 3.726 μs / 4,064 B |

**Deferred performance follow-up:** the array-specific `Traverse` overload is 7.447 μs in this run versus 3.055 μs for the `IEnumerable` control in the same run, while saving 32 B. The direct overload meets the output-array-only allocation test but loses on time. The owner explicitly asked to leave this investigation for another occasion and continue the remaining P1 tasks. Do not claim a speedup; keep this discrepancy visible in §7. The list overload improves both time and allocation. All non-materializing array/list operations measured 0 B; `Partition` remains at 12,480 B until P1/T5.

#### P1/T4 — unit-result array and read-only-list overloads — remeasured 2026-11-07

T4 adds the indexed overloads for `Result[]` and `IReadOnlyList<Result>`, so only the unit-row `Combine` changes behavior. The benchmark also re-ran the other six methods; their means stayed inside run-to-run variation and are not restated here. Same BenchmarkDotNet 0.15.8 `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14, one complete run:

| Method | Source | P1/T3 mean / allocated | P1/T4 mean / allocated |
| --- | --- | ---: | ---: |
| Combine (unit `Result`) | Array | 867.5 ns / 0 B | 682.0 ns / 0 B |
| Combine (unit `Result`) | List | 1.161 μs / 0 B | 1,208.2 ns / 0 B |

**Readout:** both sources stay at 0 B, which is the point of the change. The array row moved 21% faster and the list row 4% slower; both are single-run comparisons against a different run, and §2 requires a non-overlapping confidence interval plus a reproducing second run before a difference counts as a fact, so no speed claim is made here. The `IEnumerable<T>` overloads are untouched and remain the control.

#### P1/T5 — `Partition` pooled buffers — remeasured 2026-11-07

`Partition` now rents both buffers and copies into exactly sized arrays instead of growing two `List<T>`. Two post-change samples were taken with the same BenchmarkDotNet 0.15.8 `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14: one full 14-row collection run and one filtered run containing only these two rows.

| Method | Source | Pre-change (two runs) | Post-change (two runs) |
| --- | --- | ---: | ---: |
| Partition | Array | 2.858 μs / 12,480 B · 3.930 μs / 12,480 B | 3.756 μs / 4,048 B · 4.131 μs / 3.95 KB |
| Partition | List | 3.150 μs / 12,480 B · 3.409 μs / 12,480 B | 4.456 μs / 4,048 B · 4.557 μs / 3.95 KB |

**Readout — allocation wins, list time loses.** Allocation drops 67% on both sources, from 12,480 B to the two exactly sized output arrays, and stays at that level across both samples. Time does not follow:

- **Array: no resolvable difference.** The two post-change means (3.756, 4.131 μs) bracket the second pre-change mean (3.930 μs) and their intervals overlap it. No claim either way.
- **List: a loss, reproduced.** Both post-change means (4.456 ± 0.021, 4.557 ± 0.061 μs) sit outside the intervals of both pre-change means (3.150, 3.409 ± 0.068 μs), so by §2 this is a fact, not noise: roughly 30% slower.

**Cause.** The `IEnumerable<T>` overload is the one that lost. `List<T>` growth is amortized and `ToArray()` copies once from a contiguous block whose count is already known; the pooled version adds a rent, a capacity test per element, a copy per output array and a return, and saves only the intermediate arrays. The indexed array and read-only-list overloads read the count up front, so they pay the same rent/copy/return without the growth they were never paying before.

**Why it is tracked rather than reverted.** §2 makes allocation a hard rule with no tolerance and speed a comparative question. The operation now allocates the minimum possible (its two output arrays, which it must return), which is what P1 exists to achieve. The ~1.1 ns per element on a 1,000-element list is accepted as the price of that floor, the same class of trade as the array `Traverse` row above.


### Serialization — P0 baseline and P1 remeasurements — measured 2026-11-06

`SerializationOperationBenchmark` measures the factory-based `AddResulTusConverters()` path with `DefaultJob`. The `Result<int>[]` rows use 1,000 successful values and expose the per-element converter lookup. Input JSON and serializer options are prepared in `GlobalSetup`; benchmark outputs escape through instance sinks read in `GlobalCleanup`.

P0's pre-change baseline and the P1 remeasurements all used BenchmarkDotNet 0.15.8, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14, `DefaultJob`. The initial run produced all ten rows. P1/T1 updated the three rows affected by `ErrorType` parsing; P1/T2's repeated cache remeasurements are shown separately below.

| Method | Mean | Allocated |
| --- | ---: | ---: |
| Serialize `Result<int>` success | 177.8 ns | 80 B |
| Serialize `Result<int>` failure | 310.9 ns | 224 B |
| Deserialize `Result<int>` success | 212.3 ns | 0 B |
| Deserialize `Result<int>` failure | 500.20 ns | 112 B |
| Serialize `Result<int>[1000]` | 85.444 μs | 61,808 B |
| Deserialize `Result<int>[1000]` | 159.317 μs | 97,680 B |
| Serialize `Error` | 246.1 ns | 176 B |
| Deserialize `Error` | 343.33 ns | 120 B |
| Serialize `ErrorType` | 110.9 ns | 48 B |
| Deserialize `ErrorType` | 81.57 ns | 0 B |

**P1/T1 remeasurement:** unescaped `ErrorType` deserialization now allocates 0 B instead of 40 B. Deserializing a failed `Result<int>` and an `Error` each allocate 40 B less than P0 because their nested `ErrorType` name no longer becomes a string. Their observed means were 500.20 ns (P0 513.9 ns), 343.33 ns (P0 367.2 ns), and 81.57 ns (P0 115.3 ns) for `Result<int>` failure, `Error`, and `ErrorType`, respectively; single-run time deltas are descriptive, not a ranking. P1/T2 will remeasure the result converter rows and update them in its own commit.

**Readout:** this is a serialization baseline, not a comparison against other libraries. `Result<int>` success deserialization allocates 0 B. Array rows include the JSON string or materialized result array and all per-element work; they are not an isolated allocation measure of converter lookup.

#### P1/T2 — cache the payload converter per options instance

The pre-cache column is the P1/T1 serialization run, immediately before T2. The two post-cache columns are independent full runs with the same `DefaultJob`. All four affected operations allocate the same bytes as before; these rows isolate the repeated converter-lookup time from the output/result-array allocations.

| Operation | Before cache | P1/T2 run A | P1/T2 run B | Allocated after cache |
| --- | ---: | ---: | ---: | ---: |
| Serialize `Result<int>` success | 175.21 ns | 164.39 ns | 165.38 ns | 80 B |
| Deserialize `Result<int>` success | 217.81 ns | 196.34 ns | 193.25 ns | 0 B |
| Serialize `Result<int>[1000]` | 90.827 μs | 69.322 μs | 73.011 μs | 61,808 B |
| Deserialize `Result<int>[1000]` | 166.339 μs | 149.720 μs | 144.984 μs | 97,680 B |

Both post-cache runs are faster than the pre-cache run for all four rows, while allocations are unchanged. This is consistent with avoiding repeated `JsonSerializerOptions.GetConverter` calls; the measurements remain specific to this machine and are not a cross-library ranking. Each run produced ten rows and no benchmark issues.

### Logging — enabled versus disabled failure logging — measured 2026-11-06

`LoggingOperationBenchmark` logs one prebuilt failed `Result<int>` through a capturing `ILogger`. The logger captures the structured state reference and event count but does not format a message, so the enabled row measures the logging state and dispatch rather than a formatted string. `Enabled` is varied between false and true.

BenchmarkDotNet 0.15.8, `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14. One complete run:

| Method | Enabled | Mean | Allocated |
| --- | --- | ---: | ---: |
| LogFailure | false | 5.057 ns | 0 B |
| LogFailure | true | 26.054 ns | 64 B |

**Readout:** the disabled-level path allocates 0 B. The enabled path allocates the 64 B structured logging state; no rendered-message allocation is included because the capture logger keeps the state structured.

### Validation conversions — 1,000 issues — measured 2026-11-06

`ValidationOperationBenchmark` measures `ValidationErrors.ToDictionary()` and `ToError()` over 1,000 preconstructed issues across ten fields. The issue list is created in `GlobalSetup`, outside the measured methods.

BenchmarkDotNet 0.15.8, `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 10.0.403 / runtime 10.0.14. One complete run:

| Method | Mean | Allocated |
| --- | ---: | ---: |
| ToDictionary | 21.385 μs | 31,624 B |
| ToError | 33.04 ns | 80 B |

**Readout:** `ToDictionary` materializes the grouped dictionary and per-field message arrays. `ToError` creates the summary message string and a value-type `Error`.

### Contracts fluent validation - two rules - measured 2026-12-24

`ContractFluentBenchmark` measures one `ContractValidator<Sample>` with two property chains (Name `NotEmpty`/`MaximumLength(20)`, Email `NotEmpty`/`EmailAddress`) for a valid model and for a model with two failures. The validator, rule chains and models are created outside the measured methods. One complete filtered run described here:

BenchmarkDotNet 0.15.8, `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 11.0.101 / runtime 10.0.16. One complete run:

| Method | Mean | Gen0 | Allocated |
| --- | ---: | ---: | ---: |
| ValidateSuccess | 232.6 ns | 0.0648 | 272 B |
| ValidateFailure | 535.1 ns | 0.2632 | 1,104 B |

**Readout:** the fluent path is a measured baseline, not a zero-allocation claim. The failure row adds the issue list, two formatted messages and code strings over the success row; the success row still allocates validation-call state (the condition-cache object and async-method plumbing), so it is not presented as 0 B. No cross-library comparison is implied by this single run.

### HttpClient macro — end-to-end result pipeline vs raw HttpClient — measured 2026-11-12

`HttpClientMacroBenchmark` drives a real `HttpClient` over a hand-written fake `HttpMessageHandler`
(deterministic, zero network) and measures the whole result-producing pipeline end to end. The ResulTus
rows send through `SendResultAsync<Widget>` and consume a `Result<Widget, HttpClientError>`; the raw rows
perform the equivalent manual status check + JSON read on success and `EnsureSuccessStatusCode()` on
failure. Both camps deserialize through the same AOT-safe source-generated `JsonTypeInfo<Widget>` and
build a fresh `HttpRequestMessage` per invocation (an `HttpRequestMessage` is single-use), so the shared
request creation and JSON engine are excluded from the comparison. Every method **returns** its produced
outcome — BenchmarkDotNet 0.15.8 has no public `Consumer.Instance`, so returning the value is the
sanctioned anti-dead-code form — and the engine consumes it, which also cleaned the measurement
distributions (the 2026-11-11 series flagged `MultimodalDistribution` on three rows under the previous
field-sink keep-alive; this series carries no warnings).

Net10-only by decision: the host is `net10.0` and the benchmark is not multi-targeted — see
[Decision 002](decisions/002-benchmarks-net10-only.md).

BenchmarkDotNet 0.15.8, `DefaultJob`, Intel Core i7-6700, Windows 10 22H2, .NET SDK 11.0.100 / runtime
10.0.15. One complete run:

| Method           | Mean       | Gen0   | Allocated |
|----------------- |-----------:|-------:|----------:|
| ResulTus_Success | 1,054.8 ns | 0.3834 | 1.57 KB   |
| Raw_Success      |   889.1 ns | 0.2995 | 1.23 KB   |
| **ResulTus_Failure** | **403.1 ns** | 0.2923 | **1.20 KB** |
| Raw_Failure      | 2,715.4 ns | 0.3281 | 1.34 KB   |

**Readout — the failure path is the story, and it is not close.** On a non-success status the ResulTus
pipeline returns a failure carrying a structured `HttpClientError` in **403.1 ns / 1.20 KB**, while the
idiomatic raw baseline throws and catches an `HttpRequestException` in **2,715.4 ns / 1.34 KB** — about
**6.7x slower** and allocating ~0.14 KB more. The confidence intervals do not touch: raw
[2.682–2.749 µs] sits entirely above ResulTus [0.398–0.408 µs], so by §2 this is a fact, not a coin
flip. The cost is the throw/catch machinery and stack-trace capture, not the byte count — the exception
is only slightly larger than the `HttpClientError` object, but walking the stack and dispatching the
throw is what costs ~2.3 µs.

**Success is a measured raw win (~19%), and this time it counts.** `Raw_Success` (889.1 ns / 1.23 KB,
CI [0.879–0.899 µs]) against `ResulTus_Success` (1,054.8 ns / 1.57 KB, CI [1.035–1.075 µs]): the
intervals do not overlap, so by §2 the difference is real, not noise. The ~166 ns delta is the
result-producing wrapper's own work on the happy path — the extra async hop (`SendCoreAsync` then
`ToResultAsync`) plus constructing and deconstructing the result — paid on top of the shared request +
JSON cost both camps already bear. That is the honest trade the library offers: ~19% overhead per call
on the happy path for a 6.7x faster, allocation-light failure path. The 2026-11-11 series read this row
as a tie only because its distributions were multimodal; the cleaner keep-alive form resolved it.

**Measurement traps, recorded so they are not repeated.**

- **`HttpRequestMessage` is single-use.** The first version reused one request across iterations and
  failed every row with `InvalidOperationException: The request message was already sent.` Each method now
  builds a fresh request per invocation, which is why the request creation is shared and excluded.
- **Return the outcome; do not store it.** BDN 0.15.8 has no public `Consumer.Instance`; the sanctioned
  anti-dead-code form is returning the value from the `[Benchmark]` method. The first series kept the
  outcome in instance fields and drew three `MultimodalDistribution` warnings; the same machine, job and
  input after the refactor produced clean distributions — treat a field-sink benchmark as suspect until
  re-measured with the returned-value form.
- **The §2 zero-allocation floor does not apply here.** This is a satellite pipeline baseline, not a core
  result operation. `HttpClientError` is a class by design — it owns an `Exception` and a
  `ProblemDetails` document — and the raw baseline allocates its own exception, so the allocation column
  is a comparative baseline, never a zero-allocation claim.

### Mediator dispatch — ResulTus.Mediator vs MediatR 12.5.0 vs Wolverine 7.2.0 — measured 2026-12-20

`MediatorDispatchBenchmark` sends `Result<int>` requests through three dispatchers registered in a
`ServiceCollection`: `ResulTus.Mediator` (`AddResulTusMediator()`), MediatR 12.5.0 (`AddMediatR`, the
last Apache-2.0 release — 13+ moved to RPL-1.5/commercial) and Wolverine 7.2.0
(`IMessageBus.InvokeAsync` over `Host.CreateDefaultBuilder().UseWolverine(...)`, with
`RestoreV6Defaults()` and `WolverineFx.RuntimeCompilation` so no pre-generated types are required).
ResulTus rows cover success, one pass-through behavior, a `record struct` request through the generic
`Send<TRequest, TResponse>` overload and a failure; MediatR rows cover success, one pass-through
behavior and failure; Wolverine covers success. Request instances are created once in `GlobalSetup`
and reused; each Wolverine call still enters the message-bus pipeline.

BenchmarkDotNet 0.15.8, `DefaultJob`, `MemoryDiagnoser`, Intel Core i7-6700, Windows 10 22H2, .NET SDK
11.0.101 / runtime 10.0.16. **One descriptive run** — the owner deferred a second confirmation pass on
2026-12-20. Five rows carry a `MultimodalDistribution` warning (`ResulTusMediator_Send_Success`,
`ResulTusMediator_Send_WithBehavior`, `ResulTusMediator_Send_Failure`, `MediatR_Send_Success`,
`Wolverine_InvokeAsync_Success`); by §2 their means are descriptive only and no speed verdict is
claimed here. `ResulTusMediator_Send_StructRequest` (5 outliers removed) and `MediatR_Send_WithBehavior`
/ `MediatR_Send_Failure` carry no warning.

| Method | Mean | Error | Gen0 | Allocated |
| --- | ---: | ---: | ---: | ---: |
| ResulTusMediator_Send_Success | 25.85 ns | 0.937 ns | - | - |
| ResulTusMediator_Send_WithBehavior | 26.06 ns | 1.284 ns | - | - |
| ResulTusMediator_Send_StructRequest | 21.80 ns | 0.484 ns | - | - |
| ResulTusMediator_Send_Failure | 18.59 ns | 1.191 ns | - | - |
| MediatR_Send_Success | 146.44 ns | 7.912 ns | 0.0534 | 224 B |
| MediatR_Send_WithBehavior | 127.46 ns | 5.688 ns | 0.0535 | 224 B |
| MediatR_Send_Failure | 127.03 ns | 7.548 ns | 0.0535 | 224 B |
| Wolverine_InvokeAsync_Success | 920.96 ns | 56.703 ns | 0.1030 | 432 B |

**Readout.** The hard allocation rule separates the rows: every ResulTus mediator row allocates **0 B**,
while MediatR allocates **224 B** on every path (`Task` plus handler/pipeline plumbing) and Wolverine
allocates **432 B** per `InvokeAsync`. The single-run means point the same way (18.59–26.06 ns against
127.03–146.44 ns and 920.96 ns), but five rows are flagged multimodal and no repeat was taken, so they
are recorded as descriptive observations, not wins under §2.

### Mapper — ResulTus.Mapper vs Mapster 10.0.16 vs hand-written — measured 2026-12-23

`MapperBenchmark` maps four representative shapes through the generated `ResulTus.Mapper` methods,
Mapster 10.0.16 (`Adapt<T>`), and equivalent hand-written code: flat DTO, nested object + list,
convention flattening (`Customer.Name` → `CustomerName`, `Customer.Address.City` →
`CustomerAddressCity`) and `Dictionary<string, LineSource>` → `Dictionary<string, LineDto>`. Mapster
is warmed in `GlobalSetup` so its first-call compilation is outside the measurement; every mapped
object is stored in a sink field and a short value is returned so allocations cannot be eliminated.
AutoMapper is omitted: every MIT release line is below 15.1.4 and carries unresolved high-severity
NuGet advisories, while the patched 15.1.4+ line is RPL-1.5/commercial (the same licensing boundary
that keeps MediatR pinned at 12.5.0). Mapster is a benchmark-only reference; no shipped package
gains a dependency.

BenchmarkDotNet 0.15.8, `DefaultJob`, `MemoryDiagnoser`, Intel Core i7-6700 3.40GHz (Skylake, 8
logical / 4 physical cores), Windows 10 22H2, .NET SDK 11.0.101 / runtime 10.0.16, X64 RyuJIT
x86-64-v3. **Two runs** on the same machine/SDK:

| Method | Run 1 Mean | Run 2 Mean | Gen0 | Allocated |
| --- | ---: | ---: | ---: | ---: |
| Flat_ResulTus | 9.36 ns | 11.50 ns | 0.0134 | 56 B |
| Flat_Mapster | 18.96 ns | 18.91 ns | 0.0134 | 56 B |
| Flat_HandWritten | 10.65 ns | 10.71 ns | 0.0134 | 56 B |
| Order_ResulTus | 72.83 ns | 73.47 ns | 0.0918 | 384 B |
| Order_Mapster | 96.49 ns | 92.90 ns | 0.0918 | 384 B |
| Order_HandWritten | 69.68 ns | 69.84 ns | 0.0918 | 384 B |
| Flatten_ResulTus | 10.86 ns | 10.52 ns | 0.0115 | 48 B |
| Flatten_Mapster | 20.04 ns | 20.04 ns | 0.0115 | 48 B |
| Flatten_HandWritten | 10.00 ns | 9.82 ns | 0.0115 | 48 B |
| Dictionary_ResulTus | 105.62 ns | 105.83 ns | 0.1090 | 456 B |
| Dictionary_Mapster | 270.16 ns | 261.98 ns | 0.1545 | 648 B |
| Dictionary_HandWritten | 102.46 ns | 101.86 ns | 0.1090 | 456 B |

**Readout.** The generated mapper matches the hand-written mapping on allocation in every shape
(56 B / 384 B / 48 B / 456 B) and stays within roughly 0–12% of its mean across the two runs — the
flat sign flipped between runs, so that gap is not resolvable on this hardware. Against Mapster the
generated mapper was faster in both runs on every shape (about 1.3x on nested+collection, 1.6x–2.0x
on flat, 1.9x on flattening and 2.5x–2.6x on dictionaries) and the dictionary row allocates **192 B
less** per operation (456 B vs 648 B). No row carries a multimodal warning.

### Wave 4 — functional benchmark inventory

Issue #330 adds Release/net10.0 BenchmarkDotNet fixture definitions. Each case checks observable
outputs in `GlobalSetup` before BenchmarkDotNet collects data. The rows below distinguish completed
scoped historical measurements from scenarios awaiting measurement at the time. The previously existing
destination update methods are not part of the measured Mapper table above. Follow each measurement
link for two-run results, hardware, runtime, allocation figures and the limitations of that specific host.

| Fixture / method (filter) | Parameter cases / input per operation | Time / allocations / repeat |
| --- | --- | --- |
| `MapperBenchmark.Update_ResulTus` | One existing destination, five source properties | [Measured: Mapper Update](benchmarks-mapper-update-2026-12-29.md) |
| `MapperBenchmark.Update_HandWritten` | Same existing destination shape, five properties | [Measured: Mapper Update](benchmarks-mapper-update-2026-12-29.md) |
| `FallibleMapperBenchmark.HandWritten` | Success, EarlyFailure, LateFailure; two string-to-int fields | [Measured below](#fallible-mapper--scoped-two-run-observation-2026-12-29) |
| `FallibleMapperBenchmark.Generated` | Same cases and converters; destination constructed only on success | [Measured below](#fallible-mapper--scoped-two-run-observation-2026-12-29) |
| `TraversalReportBenchmark.CollectSequential` | 1,024 / 16,384 rows × all-success / errors at first and last indexes; sequential async collect-all | [Measured: collections](benchmarks-collections-2026-12-29.md) |
| `TraversalReportBenchmark.CollectParallel` | Same rows and projection; degree 4 | [Measured: collections](benchmarks-collections-2026-12-29.md) |
| `TraversalReportBenchmark.CollectBatches` | Same rows, degree 4, batch size 128; consume and discard each report | [Measured: collections](benchmarks-collections-2026-12-29.md) |
| `ContractContextBenchmark.FixedRule` | Single child + 16 collection children; Success, EarlyFailure (single), LateFailure (last collection child) | [Measured: contracts](benchmarks-contracts-2026-12-29.md) |
| `ContractContextBenchmark.ContextRule` | Same source, threshold, messages, codes and paths using pre-created context | [Measured: contracts](benchmarks-contracts-2026-12-29.md) |
| `WorkflowCompositionBenchmark.Inline` | Three synchronous transformations; failure step 0 (none), 1 or 3 | [Measured: workflow](benchmarks-workflow-2026-12-29.md) |
| `WorkflowCompositionBenchmark.Composed` | Same transformations and result, first two via reusable workflow | [Measured: workflow](benchmarks-workflow-2026-12-29.md) |
| `WorkflowCompositionBenchmark.Observed` | Same composed workflow with synchronous counting observer | [Measured: workflow](benchmarks-workflow-2026-12-29.md) |
| `ResilienceDeadlineBenchmark.WithoutDeadline` / `WithDeadline` | Same completed `ValueTask<Result<int>>` success, with and without the optional total deadline | [Measured: post-EVO campaign](#post-evo-campaign--measured-2026-12-30) (earlier [untimed fixture proof](https://github.com/sergteje/ResulTus/actions/runs/52716068087)) |
| Workflow `Parallel` (#348) | Explicit bounded fan-out, independent branch state and ordered merge | UNMEASURED — no retained BDN fixture; functional and packed/AOT evidence only |

Historical provenance for the five repeated measurements (all on 2026-12-29):

Each recorded source SHA below is the actual checked-out PR merge commit from the run's
`git log -1 --format=%H` output, not merely the pull request head. All used BDN 0.15.8
DefaultJob, Release, SDK 11.0.101 / runtime 10.0.16, and Ubuntu 24.04 shared runners
(4 logical / 2 physical cores). Each pair of runs was sequential on its own host; the
hosts differ across groups, so no cross-group or current-main timing comparison is justified.

| Scenario group | Actual checkout SHA | Shared runner CPU | Timing run |
| --- | --- | --- | --- |
| Mapper Update | `0d47a12e7c257a915a80116ebce6cef2df368673` | Intel Xeon Platinum 8370C 2.80 GHz | [52612032719](https://github.com/sergteje/ResulTus/actions/runs/52612032719) |
| Fallible Mapper | `5986ad2dd43d3d4959c6289e5b45755f42234a6d` | AMD EPYC 9V74 2.87 GHz | [52539684878](https://github.com/sergteje/ResulTus/actions/runs/52539684878) |
| Collections traversal | `4fcdfc72532ed86531a9cb7e13e773c87bbbbfa6` | AMD EPYC 7763 3.24 GHz | [52543117090](https://github.com/sergteje/ResulTus/actions/runs/52543117090) |
| Contracts context | `02606f604c5bab96987f708fdcf925c4ce62e8ec` | AMD EPYC 7763 3.24 GHz | [52610474903](https://github.com/sergteje/ResulTus/actions/runs/52610474903) |
| Workflow composition | `4a8b780a1b9b35845af1ecc2672ddbca8f5b1f70` | Intel Xeon 6975P-C 3.87 GHz | [52542965880](https://github.com/sergteje/ResulTus/actions/runs/52542965880) |

Compared with these checkouts, main through `7e1aa44635e512ec9b9910df35456e361a4c2bd8`
has subsequent changes in Mapper generator extraction, Collections traversal, Contracts
validation, and Workflow execution/observation. The measurements remain valid historical
observations for their exact source and fixture, not timings or allocation baselines for
the later implementation. Any current-version claim needs the corresponding targeted rerun.

Additional bounded evidence (not repeated performance measurements):

- Collections fail-fast (#345) has one exploratory ShortRun with 18 rows
  ([52656217521](https://github.com/sergteje/ResulTus/actions/runs/52656217521));
  terminating at the first error changes the admitted workload, so a shorter failed run is
  not an equivalent-work speedup. Batch acceptance (#346) has one four-row scoped DefaultJob
  plus separately sampled managed heap and report-size bounds on synthetic 10k/100k inputs
  ([52663857692](https://github.com/sergteje/ResulTus/actions/runs/52663857692)).
  Samples are not transient peak or process memory and do not replace repeated measurements.
- Bounded Workflow `RepeatWhile` (#347) has one exploratory ShortRun, 12 rows, before
  parallel Workflow was implemented ([52671218621](https://github.com/sergteje/ResulTus/actions/runs/52671218621)).
  The additional predicate checks and opt-in observation paths are not identical work;
  no current-main or improvement claim follows.
- The total-deadline (#350) fixture validates identical successful values through the
  existing `--verify-wave4-fixtures` entry point, with no BenchmarkDotNet timing run.
  A parallel Workflow (#348) benchmark does not yet exist; future samples should separately
  identify equivalent successful work, actually admitted failed work and observer/compensation
  behavior rather than infer a speedup from stopping earlier.

Scope and limitations:

- The mapper compares identical parsing, source data, failure payload and destination shape;
  construction of validators, mappers, inputs and workflow definitions stays outside measurement.
- Collection rows use a synthetic `Task.Yield` projection, with no delay, network or actual I/O.
  Every row validates input order, values/errors, counts and batch offsets and consumes every
  result; the batch row intentionally does not retain prior reports. Report elapsed time per
  entire import, total per-operation allocated bytes and derived rows/s. Allocation is not
  peak live memory; these runs did not measure peak live memory. A separate controlled memory
  probe is required before any peak-memory claim.
  Parallel scheduling noise may dominate and must be recorded. Functional errors do not stop
  a collect-all import; this is not a fail-fast comparison.
- Nested validation compares equal fixed and contextual thresholds and equal error fields,
  codes and messages. The context object is reused, so this is not an end-to-end context
  creation or DI benchmark. Workflow observation counts are verified; the observer performs
  no export, instrumentation I/O or business work. No compensation or recovery timing is inferred.
- These are bounded first scenarios. Larger nested graphs, async child predicates and
  Workflow compensation/activity/export paths remain unmeasured; no extrapolation is permitted.

Exact targeted reproduction commands (run only after owner authorizes measurements; repeat on
one machine/SDK/runtime with `DefaultJob` and `MemoryDiagnoser` per §5):

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*MapperBenchmark.Update_*"
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*FallibleMapperBenchmark*"
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*TraversalReportBenchmark*"
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*ContractContextBenchmark*"
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*WorkflowCompositionBenchmark*"
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*ResilienceDeadlineBenchmark*"
```

Record the actual machine, SDK, runtime, configuration, per-case means, allocated bytes, GC
columns and both repeated runs before making a comparison. Flag distribution and noise warnings;
retain unsupported comparisons as unmeasured. No Core allocation floor changes.

### Post-EVO campaign — measured 2026-12-30

Issue [#393](https://github.com/sergteje/ResulTus/issues/393) repeats the complete **registered**
benchmark suite after the coordinated public NuGet release and Arquitectura adoption. The
original [run 52783130178](https://github.com/sergteje/ResulTus/actions/runs/52783130178)
built the exact released source `462d559e08478f72fb16265897c6b9d48df2fac1`, not downloaded
ResulTus NuGet binaries. Its temporary measurement workflow commit was
`c9fa70f71f8a0ad498adfdb7f28808d9a1c997f4`. Six separate GitHub-hosted Ubuntu 24.04 runners
(one per group, four logical / two physical cores each) performed two consecutive passes on the
same host per group, using Release, BenchmarkDotNet 0.15.8, DefaultJob, MemoryDiagnoser, SDK
11.0.101 and .NET 10.0.16. Both untimed Wave 4 and strict-envelope fixture gates passed.
Each group's exact expected method/parameter keys were checked against its CSV in each pass:
21 classes, 209 rows per pass, 418 observations originally, no missing or duplicate keys.
The comparator pins are ZeroResult 1.0.0, ErrorOr 2.1.1, CSharpFunctionalExtensions 3.7.0,
FluentResults 4.0.0, Mapster 10.0.16, MediatR 12.5.0 (Apache-2.0) and Wolverine 7.4.3
(MIT), both Wolverine packages at 7.4.3; Microsoft.Extensions.DependencyInjection is
10.0.16. The historical Wolverine 7.2.0 result above is a different comparator version.

| Group | Classes | Rows/pass | CPU model | Actions artifact | SHA-256 |
| --- | ---: | ---: | --- | --- | --- |
| Core | 4 | 34 | AMD EPYC 9V74 | [18256144839](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18256144839) | `66bdb6b36f18b83d6588e37f721daf18999d642e17d56b4bb009fb1c8675ff13` |
| Collections | 4 | 54 | AMD EPYC 9V45 | [18255979755](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18255979755) | `aaa6fc648f733cfac2c6d02a9ff3326619f5bc91ea6af2c5143e72c2886d86c0` |
| Serialization | 3 | 66 | AMD EPYC 9V45 | [18258845465](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18258845465) | `0d3cae4555e4667aada06d857fe01887c322cde3f88216fa397f3c0661638568` |
| Adapters | 7 | 27 | AMD EPYC 9V74 | [18257135295](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18257135295) | `4d7c75dcb8c1de190b86acdc9fb619b2db26f237516e0ab6d5ed0a13ade630e7` |
| Mapper | 2 | 20 | AMD EPYC 7763 | [18255289855](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18255289855) | `a8b91d05e9e60fc2c590bdcb881b69a53a3f1a99a39516d49b9c7a3f6a337389` |
| Mediator | 1 | 8 | AMD EPYC 7763 | [18254028935](https://github.com/sergteje/ResulTus/actions/runs/52783130178/artifacts/18254028935) | `72dafefbb04107a3d6f10f160a9713d9f55fcc4726319175559728d84b9a8218` |

Raw per-pass CSV/HTML, logs, environment and dependency information are in the artifacts
(standard 30-day retention). BenchmarkDotNet reports arithmetic mean, half-width of its
99.9% confidence interval (Error), standard deviation and managed allocated bytes per operation.
`-` in the allocation column indicates no reported allocation; it is not a timing verdict.
The consolidated readable HTML and normalized evidence were separately delivered to the owner.

#### Corrective measurements

The original observations remain preserved; two fixture-only corrections were independently
reviewed, verified untimed and rerun twice on their own isolated hosts. No shipped implementation,
dependency pin or package version changed. There are **472 retained observations** including
the original 418, 16 corrective Mediator observations and 38 corrective Core observations,
not 472 distinct scenarios or equally valid comparisons.

| Correction | Measured source SHA | Proof workflow SHA | Runner / rows | Raw artifact / SHA-256 |
| --- | --- | --- | --- | --- |
| [#400](https://github.com/sergteje/ResulTus/pull/400) — Mediator behavior | `d247d3570a52538f20d1fac44964a8e6671a3bcc` | `a5e8e1760a78e97014bea22934f27720b97a5470` | Intel Xeon 6975P-C, 8 × 2 | [18259630441](https://github.com/sergteje/ResulTus/actions/runs/52792306914/artifacts/18259630441) / `78551a46c141aad64cd3927bbae29f56541c3523310430daea558c8f605c04fb` |
| [#401](https://github.com/sergteje/ResulTus/pull/401) — observable Core creation/allocation | `5d879c04b2b3ddad696f6f1fdd4d32ef4c042e53` | `b67b8724e085161299eab1de5be974a6cc46e4e0` | Intel Xeon 6973P-C, 19 × 2 | [18259673811](https://github.com/sergteje/ResulTus/actions/runs/52792078625/artifacts/18259673811) / `2eb8ba221fe13f777f6c5d8fd80766a27b16b365dae138db5638678a10210c85` |

Both use the same OS, SDK, runtime and BDN version as the original campaign. The corrected
source fixtures are now integrated; their main-branch CI runs are
[52794355802](https://github.com/sergteje/ResulTus/actions/runs/52794355802) and
[52798951946](https://github.com/sergteje/ResulTus/actions/runs/52798951946).
Do not compare the absolute times of these Intel hosts to the original AMD hosts or infer a
product optimization from changing the fixture.

**Core.** The original creation/allocation rows used non-escaping results: 27 original
observations carried `ZeroMeasurement`. #401 stores each concrete result in a typed field
and checks its value outside measurement. It aligns the ResulTus failure allocation row to
the generic result shape. The corrected ResulTus rows have no zero-measurement warning;
eight peer observations still do. Their latency is unresolved, not zero-duration work.

| Observable creation | Mean pass 1 | Mean pass 2 | Allocated/op |
| --- | ---: | ---: | ---: |
| ResulTus success | 3.8987 ns | 3.9092 ns | 0 B reported |
| ResulTus failure | 2.4318 ns | 2.4136 ns | 0 B reported |
| ErrorOr failure | 15.3743 ns | 14.0607 ns | 88 B |
| ZeroResult failure | 7.4803 ns | 6.9381 ns | 32 B |
| FluentResults failure | 44.4833 ns | 46.1886 ns | 272 B |
| CSharpFunctionalExtensions failure | 1.5462 ns | 1.5995 ns | 0 B reported |

The latter uses a string error; the measured as-used advantage is not evidence that an
equally rich error would be cheaper. Typed-field storage is included in these timings.
The original Match success means are sub-nanosecond ties by §2; original failure
means are 1.0091/1.0103 ns (ResulTus), 0.7322/0.7347 ns (ErrorOr) and
0.8572/0.8542 ns (ZeroResult), a small as-used disadvantage, not an equivalent-rich-payload
comparison. Original unique-message failure retained the zero reported allocation for
ResulTus and CSharpFunctionalExtensions; their timing rows had multimodal warnings in
pass 1 and pass 2 respectively, and their means do not support a formal verdict.

**Collections.** For the synthetic collect-all CPU-bound workload of 16,384 successful
rows, sequential traversal measured 5.08/4.95 ms, parallel 5.13/5.27 ms and
batches 5.55/5.31 ms; parallel and batch jobs allocated about 2.1 times the sequential
total. This is not a general I/O parallelism benchmark or a peak-memory measurement.
The original `Combine` pass 2 has a multimodal warning; there is no per-parameter attribution
in the warning text. The 1,000-element array indexed `Traverse` versus `TraverseEnumerable`
comparison repeats the earlier documented time disadvantage: 5.936/5.880 µs vs
1.617/1.528 µs, with the same input, selector and result count, and a 32 B allocation
saving (4,024 vs 4,056 B/op). The owner previously deferred profiling; these measurements
contain no disassembly or demonstrated cause and warrant no inferred implementation change.

**Serialization.** Strict and compatible successful reads used the same UTF-8 data and
metadata path. The strict/compatible mean ratio ranges were 1.227–1.834 in pass 1 and
1.267–1.860 in pass 2; allocated bytes were identical in every one of the 44 paired
successful-read observations. This measures the cost of extra validation, not a pure
same-semantics speed comparison. For the ambient GenericLarge input (17,436 bytes),
strict measured 28.87/28.03 µs vs compatible 21.62/20.42 µs, both 82,160 B/op.
Compatible read pass 1 and compatible acceptance of the invalid fixture pass 2 carry
multimodal warnings without per-parameter attribution. The invalid accept/reject rows
have intentionally different outcomes and no speed ratio is valid.

**Adapters.** The synthetic fake-HTTP success pipeline measured 1041.5/1032.7 ns
vs raw 794.5/796.3 ns; failure-as-Result measured 378.8/381.4 ns vs the raw
throw/catch path at 2310.1/2328.6 ns, with different failure handling (not real network
latency). Deadline is now timed: optional total-deadline overhead on the already-completed
success fixture measured 629.8/650.4 ns and 704 B/op vs 163.1/168.7 ns and 40 B/op
without it. The observation path in Workflow adds 40 B/op and expected overhead relative to
the unobserved composed/inline path. Contract context and fixed thresholds have the same
allocations with no consistent timing winner across both passes. Disabled logging reported no
allocation, enabled logging 56 B/op; Validation conversions reported 31,624 B/op
(`ToDictionary`) and 80 B/op (`ToError`), different semantics.

**Mapper.** Generated flat mapping measured 9.552/9.490 ns vs Mapster 18.197/18.643 ns;
the dictionary case measured 98.730/94.752 ns and 456 B/op vs 214.772/213.371 ns
and 648 B/op. Hand-written ordinary mapping remains competitive; Update is near parity
without reported allocation and no stable timing verdict. Fallible generated success
observed about 19–23% timing overhead versus hand-written, with the same 24 B/op;
early failure is about 11% slower without reported allocation in both paths.
Late failure differences are small. These comparisons do not establish improvement over the
previous December 29 host.

**Mediator.** #400 explicitly registers the closed MediatR pass-through behavior.
Untimed witness checks prove all six bare dispatches execute neither behavior and both
behaved dispatches execute exactly their own behavior once. Both measured behavior paths
use symmetric inactive witness checks. The original AMD behavior pair was not equivalent
and is historical only; its other rows remain preserved, but use the corrected same-host
comparison below rather than mixing passes or hosts.

| Corrected dispatch | Mean pass 1 | Mean pass 2 | Allocated/op |
| --- | ---: | ---: | ---: |
| ResulTus success | 15.367 ns | 15.613 ns | 0 B reported |
| MediatR success | 59.224 ns | 59.715 ns | 224 B |
| ResulTus with behavior | 15.355 ns | 15.328 ns | 0 B reported |
| MediatR with behavior | 113.404 ns | 126.287 ns | 464 B |
| ResulTus failure | 5.296 ns | 5.468 ns | 0 B reported |
| MediatR failure | 56.660 ns | 57.281 ns | 224 B |
| ResulTus struct request | 14.265 ns | 14.964 ns | 0 B reported |
| Wolverine inline success | 453.867 ns | 456.084 ns | 432 B |

MediatR bare success pass 2 is multimodal, so §2 precludes a formal speed verdict for that
pair. Its behavior means also drift between passes, although the gap is large and direction
repeats; report both, not a single headline factor. Failure and Wolverine inline success have
repeat-direction differences in this synthetic dispatch only; there is no equivalent Wolverine
failure, behavior or struct-request row. Allocation remains a separate observation.

The result is a measured, scoped baseline, not universal benchmark victory or production
performance. Shared runner frequency/scheduling, outliers, unresolved near-noise timings
and multimodal rows remain limitations. The complete registered suite does not measure
every API: Workflow Parallel, RepeatWhile, and fail-fast exploratory scenarios have no
retained timed fixture in this campaign. No new NuGet publication is warranted for the
fixture corrections or this report.

## 5. Reproduction

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks
```

Rules for a valid run:

- Never run two benchmark processes concurrently. CPU contention invalidates every number.
- Always `Release`. Debug measurements are meaningless.
- Use the pinned `DefaultJob` — no shortcuts, no `InProcess`.
- Compare only runs produced on the same machine and SDK.
- **Run a suspect row at least twice.** On this hardware the run-to-run spread is 0.2–0.4 ns, larger than most of the effects being measured. A single run is an anecdote, not a measurement.
- **Never call a sub-nanosecond difference a win or a loss without a repeat.** See §4.1, Finding 4.

## 6. Historical standing

The table below preserves earlier dated measurements, not current repeat results. For the
30 December campaign (including corrected Core and Mediator evidence), see the
[post-EVO campaign](#post-evo-campaign--measured-2026-12-30).

Measured 2026-10-29, Intel Core i7-6700, .NET SDK 10.0.403, post-B1 (`Error` 24 B, `Result<int>` 32 B). The failure-path row was measured 2026-11-06 on the same machine and SDK.

| Benchmark area | Standing | Margin |
| --- | --- | --- |
| Creation — success | **Historical timing inconclusive** | near-zero rows do not rank the libraries; see the observable #401 fixture |
| Creation — failure | **Historical timing inconclusive** | near-zero denominator; no speed ratio or allocation verdict from unobservable results alone |
| Match — vs FluentResults | **Win** | 23x / 14x, 0 B vs 96 B / 88 B |
| Match — vs CSharpFunctionalExtensions | **Win** | 2.1x / 1.4x |
| Match — vs ZeroResult | **Tie on success, unresolved loss on failure** | 0.9235 vs 0.9391; failure 1.3834 vs 0.7818 did not reproduce (§4.1, Finding 4) |
| Match — vs ErrorOr | **Unresolved, ErrorOr ahead** | ahead in every run, magnitude swung 33% → 250% |
| Allocation — success | **Historical timing inconclusive** | near-zero means; see the observable #401 fixture for allocation evidence |
| Allocation — failure | **Historical timing inconclusive** | zero measurement is not a speed ranking or sufficient allocation evidence on its own |
| Failure path from a unique message | **Win on allocation vs 3 of 4, tie vs CSharpFunctionalExtensions** | 0 B vs 32 B / 88 B / 272 B / 0 B; 3.0x–18x faster, 1.08x ahead of the 0 B competitor (§4.6) |
| Struct size — generic tier | **Win** | `Result<int, 8-byte error>` = **13 B**, measured against the aligned 16 B alternative with no resolvable performance gain (§4.5); every competitor is 16 B |
| Struct size — default tier | **Documented loss** | `Result<int>` 32 B vs 16 B; deliberate trade for zero allocation on both paths |
| Array traversal — vs 16 B competitors | **Documented loss** | 1.25x–1.47x slower (success), 1.08x–1.26x (failure); the 32 B stride is the cause (§4.4) |
| Array traversal — 32 B vs 40 B | **Marginal win for 40 B → 32 B** | ~3.5% at the 256 KiB L2 boundary, unresolved elsewhere (§4.3) |
| Array traversal — vs FluentResults | **Win** | 25x–28x faster, and it allocates 96 KB–960 KB per traversal |
| Collections — P1/T3 | **Measured, not compared** | Indexed array/list overloads: non-materializers 0 B; Sequence/Traverse output-only 4,024 B. Array Traverse time follow-up deferred; Partition remains 12,480 B (§4.7) |
| Serialization — satellite baseline | **Measured, not compared** | `Result<int>` success deserialization allocates 0 B; 1,000-result array deserialization allocates 97,680 B (§4.8) |
| Logging — satellite baseline | **Measured, not compared** | Disabled failure logging allocates 0 B; enabled logging allocates 64 B (§4.9) |
| Validation — satellite baseline | **Measured, not compared** | `ToDictionary` allocates 31,624 B over 1,000 issues; `ToError` allocates 80 B (§4.10) |
| Contracts fluent validation | **Measured baseline, not compared** | Two-rule validator: success 232.6 ns / 272 B, failure 535.1 ns / 1,104 B on .NET 10.0.16; one filtered run (Contracts fluent validation section) |
| Mediator dispatch — vs MediatR 12.5.0 / Wolverine 7.2.0 | **Allocation win; speed descriptive pending repeat** | 0 B on every ResulTus row vs 224 B (MediatR) and 432 B (Wolverine); one run with multimodal warnings, no second pass (Mediator dispatch section) |
| Mapper — vs Mapster 10.0.16 / hand-written | **Tie with hand-written on allocation/time; faster than Mapster** | Two confirmed runs: identical allocations to hand-written (Mapster +192 B on dictionaries); ResulTus 1.3x–2.6x faster than Mapster on every shape (Mapper section) |

**The north star is met on allocation, met on the generic tier's size, and not met on the default tier's size — that last one is now a written decision, not an open issue.** The allocation result now has its head-to-head: §4.6 measures the failure path from a unique, uncached message, and the answer is ResulTus **0 B**, `ZeroResult` **32 B**, `ErrorOr` **88 B**, `FluentResults` **272 B**, and `CSharpFunctionalExtensions` **0 B**. The pre-2026-11-06 claim that every competitor allocates one object per failure was **wrong for `CSharpFunctionalExtensions`**: its error is a plain `string`, so it allocates nothing once the message exists. ResulTus ties it on allocation and differentiates on payload — `Code`, `Message` and `Type` inline for the same 0 B. The default `Result<T>` is 2x the competitors' size on purpose: it is the ergonomic tier, and it is the only one of the five that keeps a rich error stored inline — and §4.4 is the price of that decision stated as a number.

## 7. Known open gaps

| Area | Status |
| --- | --- |
| `Match` vs ErrorOr | **Unresolved, ErrorOr ahead.** Ahead in the 2026-10-27 baseline and again on 2026-10-29 (`0.7175` vs `0.9235` success, `0.5482` vs `1.3834` failure), but the failure-path margin swung from 33% to 250%, so the magnitude is not trustworthy. Direction is consistent; size is not. |
| `Match` vs ZeroResult on failure | **Unresolved.** 2026-10-27 measured us at `0.9095` against `0.8301`; 2026-10-29 measured `1.3834` against `0.7818`. Our own row moved 52% between runs, so no verdict is available on this hardware. |
| `Match` outcome overall | **Noise-floor tie** against every 16-byte competitor except the failure-path question above. The delegate is the entire measurable cost; removing it makes the JIT eliminate the operation, so it cannot be measured. |
| `Result<int>` was 40 B instead of 16 B | **Fixed 2026-10-28.** `Error` lost its untyped `Metadata` dictionary (32 → 24 B) and `Result<int>` is now **32 B**, zero allocation on both paths. The 16 B target was rejected: incompatible with the allocation contract. See **[Decision 001](decisions/001-result-struct-size.md)**. |
| `[StructLayout(Pack = 1)]` | **Fixed 2026-10-29.** Removed from `Error` (runtime realigns: 40 B either way) and from `Result<T>` (its inline `Error` holds references, so the same realignment applies: 32 B either way). Kept only on `Result<TSuccess, TError>`, where it is honored when the error type holds no references and yields the measured 13 B. The attribute now exists only where it is measured to do something. |
| Alignment of the generic tier | **Closed 2026-10-29 — no resolvable difference, 13 B kept.** Measured in §4.5: the aligned 16 B stride was 2.5% faster in one cell and 1.5%–5.0% slower in three, with a within-layout spread larger than the effect. |
| **Failure-path allocation vs competitors** | **Fixed 2026-11-06.** Measured in §4.6 with a unique, uncached message per invocation: ResulTus **0 B**, `ZeroResult` 32 B, `ErrorOr` 88 B, `FluentResults` 272 B, `CSharpFunctionalExtensions` **0 B**. The original claim "one object for each of the other four" was wrong for `CSharpFunctionalExtensions`, whose error is a plain `string`; ResulTus ties it on allocation and wins on payload. |
| **Array traversal vs competitors** | **Fixed 2026-10-29 — it is a loss.** Measured in §4.4: 1.25x–1.47x slower than every 16-byte competitor on the success path. The 32 B inline error is the cause and the trade is deliberate. Kept here as a standing fact, not an open question. |
| **Array-specific collection Traverse vs its IEnumerable path** | **Performance follow-up deferred by the owner 2026-11-06.** P1/T3 measured 7.447 μs / 4,024 B for the indexed array overload and 3.055 μs / 4,056 B for the IEnumerable control in one run. The indexed overload saves 32 B but is slower; do not claim a speed win. |
| **Indexed materializer allocation on the failure path** | **Accepted by the owner 2026-11-07 as a documented structural difference.** The array and read-only-list `Sequence`/`Traverse` overloads allocate their output array before the first failure is known: a 1,000-element source that fails at index 0 costs **4,024 B**, against **32 B** for the `IEnumerable<T>` path. The advantage of the enumerable path exists only for early failures — a failure halfway through has already grown that path's `List<T>` and `ToArray()` to the same order of allocation. Accepted because a materializer cannot return its result without allocating it, and both alternatives buy that early-failure saving with cost on the success path, which is the path that always runs. No behavior change; allocation on success is the output array itself. |
| **Mediator dispatch time vs MediatR/Wolverine** | **Repeated 2026-12-30.** The single 2026-12-20 run remains historical; the [post-EVO campaign](#post-evo-campaign--measured-2026-12-30) records two corrected passes, exact allocation and the remaining multimodal warning. Wolverine is now 7.4.3 rather than 7.2.0. |
| **Indexed `Partition` time on lists** | **Documented structural difference 2026-11-07.** P1/T5 cut `Partition` allocation from 12,480 B to 4,048 B on both sources and made the list overload ~30% slower (4.456 and 4.557 µs against 3.150 and 3.409 µs, reproduced, intervals not overlapping). The allocation floor is the mandatory §2 rule; the time cost is the accepted price, measured in §4.7. |
| **Mapper vs AutoMapper** | **Not measured by policy 2026-12-23.** Every MIT AutoMapper line is below 15.1.4 and carries unresolved high-severity advisories; 15.1.4+ is RPL-1.5/commercial. Mapster 10.0.16 (MIT) and hand-written code cover the comparison; revisit only if a license-compatible patched line appears. |

Every gap in this table must eventually resolve to one of: **fixed**, **noise-floor tie**, or **documented structural difference**. "We are close enough" is not a resolution.

## 8. Enforcement

- A result type change that regresses any row outside the noise floor does not merge.
- A new benchmark row must be added to this document in the same commit that adds the benchmark.
- **A benchmark run measures only the rows the change affects.** Filter to the specific benchmarks (`--filter "*Class.Method*"`) and run the whole suite only when the owner explicitly asks for a full run. An unfiltered run is minutes of measurement that answers nothing about the change under review.
- This charter is the authority. If a benchmark contradicts it, the charter wins and the benchmark is suspect.
- Mapper rows reproduce with `dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter "*MapperBenchmark*"`; the benchmark project carries Mapster 10.0.16 only as a reference.


### Fallible mapper — scoped two-run observation, 2026-12-29

BenchmarkDotNet 0.15.8 DefaultJob, Release, .NET SDK 11.0.101 and runtime 10.0.16, Linux Ubuntu 24.04 GitHub-hosted shared runner. The same runner executed both runs sequentially. The raw CSV, HTML, logs and hardware details are retained in [Actions artifact 18152458964](https://github.com/sergteje/ResulTus/actions/runs/52539684878/artifacts/18152458964) (30-day retention).

| Scenario | Method | Run 1 mean | Run 2 mean | Allocated/run |
| --- | --- | ---: | ---: | ---: |
| Early failure | Hand-written | 11.26 ns | 11.24 ns | 0 B |
| Early failure | Generated | 11.62 ns | 11.68 ns | 0 B |
| Late failure | Hand-written | 23.26 ns | 23.69 ns | 0 B |
| Late failure | Generated | 23.36 ns | 23.67 ns | 0 B |
| Success | Hand-written | 44.83 ns | 44.91 ns | 24 B |
| Success | Generated | 54.90 ns | 53.32 ns | 24 B |

These are descriptive observations on shared infrastructure, not comparisons with previously measured machines. High-priority scheduling was unavailable, and generated-success timing varied between runs; no sub-nanosecond speed claim is made. The success allocation includes the destination object. Other new benchmark scenarios were unmeasured at that snapshot; see the later [post-EVO campaign](#post-evo-campaign--measured-2026-12-30).

Reproduce with SDK 11 and .NET 10 runtime, twice sequentially on the same host:
```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*FallibleMapperBenchmark*'
```
