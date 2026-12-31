# Mutation testing pilot

Mutation testing changes an expression in an instrumented build and checks whether tests
observe the altered behavior. It complements the existing per-package 90% line coverage
gate; it does not replace that gate or prove correctness.

The first pilot deliberately scopes mutations to `ResulTus/Error.cs` and runs the existing
Core test project in Release on net10.0 with VSTest. Stryker.NET 5.2.0 is a local tool,
isolated in the test project manifest, using its .NET 10 runtime. Standard mutation
operators are enabled; there are no ignored mutation kinds or exclusions within Error.cs.
Concurrency is two workers, with the additional timeout set to five seconds per test
session. The initial Actions run discovered 118 tests but failed to capture mutant coverage, then reported no killed mutants. That run is not a valid baseline. Disabling coverage-based optimization alone still reported zero killed in run 52480065473; this is not valid evidence. The pilot now clones the exact clean commit to an external disposable directory and changes only the two copied project files to target net10.0, eliminating potential cross-target test/build assembly mismatch. All C# source and tests remain identical. Every selected mutant is evaluated against the tests. Diagnostic logging is enabled. The workflow has a 30-minute upper bound. The break threshold is zero for this
measurement pilot, not a bypass of CI line coverage or permission to ignore test gaps.

## Reproduce

Install the repository SDK (.NET 11) and .NET 10 runtime. From the repository root:

```bash
bash scripts/run-mutation-pilot.sh
```

The script restores the pinned tool and creates a new external output directory, or accepts
an explicitly supplied empty output directory outside the repository. It runs from an isolated, single-target clone of the clean commit outside the checkout, and checks that the
tracked source diff did not change. The GitHub Actions Mutation pilot workflow can also
be dispatched manually; changes to pilot configuration and tooling trigger the initial
PR validation. The normal CI and release workflow are unchanged.

Evidence consists of the raw HTML and JSON report, run log, commit/SDK/configuration
provenance, the exact project-only normalization patch, and a summary counting every reported status, with a specific killed-mutant
example. The script fails if evidence is missing or no mutation is killed. Timeouts,
compile errors, survivors, and uncovered mutants are not relabeled as killed. The
HTML report's score is for the pilot scope only, not for all of Core or all packages.

## Triage and expansion

Review surviving mutants against the public contract and add focused regression tests
for real gaps. Mark a mutant equivalent only with a documented observable-behavior
argument; compile errors and timeouts need separate investigation. Keep exclusions
explicit and individually justified. Expand to additional Core files, Extensions,
Union and Collections in reviewed increments after measuring cost and compatibility.
Do not enable a numeric PR-wide mutation gate until stable per-package evidence and
owner approval exist.

Configuration reference: [Stryker.NET configuration](https://stryker-mutator.io/docs/stryker-net/configuration/).

The diagnostic pilot uses the existing `ErrorTests.cs` under xUnit 2.9.3 in the disposable clone only. It does not exercise all Core tests or the main xUnit v3 runner. This controlled differential investigates the observed VSTest/xUnit v3 activation issue; no valid baseline is claimed until CI produces killed-mutant evidence.

## Experimental Mutato pilot (manual only)

The **Mutato Collections pilot (experimental, manual only)** workflow is a separate,
opt-in experiment. It does not replace Stryker history, the ordinary test/coverage
pipeline or release gates, and has no automatic schedule or PR trigger. In GitHub
Actions, select that workflow and select **Run workflow** on the default `main`
branch; no inputs are accepted. Dispatching another ref or repository skips the job.

The pilot is intentionally limited to the exact reviewed
`src/ResulTus.Collections/TraversalReport.cs` and two existing deterministic
`TraversalReportTests` facts (mixed source and empty/all-failure counts). The
historical isolated proof [run 52815063847](https://github.com/sergteje/ResulTus/actions/runs/52815063847)
used Mutato 0.9.15 and directly killed all three generated mutants in that one file,
with both observed tests passing. **100% is the historical one-file pilot score,
not a Collections or ecosystem-wide score.** The current workflow measures its own
trusted main snapshot; it never reuses historical verdicts.

Before execution, a fresh disposable local clone is checked against the reviewed
source/test trees and ancestor build-input manifest. The exact tool archives,
SDK/runtime, restore identity allowlist (including the current Collections public
package-validation baseline), archive bytes, licenses and current NuGet advisories
are checked. Only an ordinary trusted restore/acquisition has network access; the
native baseline, read-only setup query and single scoring worker use isolated,
non-root containers without networking or credentials, with read-only audited
inputs and hard resource/time limits. The native xUnit project metadata is adapted
only in the disposable clone; repository source and normal test/runtime
dependencies are unchanged. The unused FluentAssertions dependency is excluded
only from this isolated subset. No license exception is added for it.

The successful artifact contains host-validated source and test identity, actual
native and Mutato baseline results, compiler scope, complete catalog/report parity,
per-mutant statuses and direct test attribution, the arithmetic activation
witness, archive/manifest hashes and isolation/audit evidence. Raw tool logs,
unvalidated output, instrumented binaries and caches are not uploaded. The score
is withheld if the evidence is incomplete or if a verdict is not attributable; a
failed pilot is diagnostic and does not alter ordinary CI. The workflow retains
structured evidence for seven days.

### Maintenance and limits

Source/test subtree hashes, build-input hashes, dependency identities and the
scope are fixed in the reviewed helper. A relevant change (including a packaged
README in a pinned subtree, a package-validation baseline update or a new build
configuration) stops the pilot before scoring. Review and update the manifest only
in a separate, verified change after confirming the intended source, actual
dependency graph, licenses and advisories, and demonstrating the same bounded
activation. Do not refresh hashes automatically, supply a custom selector or
expand the scope without an explicit new review and evidence. Keep historical
Stryker and Mutato measurements separate; there is no general mutation score or
automatic tool replacement.

### Second reviewed lane: Union value semantics

The **Mutato Union pilot (experimental, manual only)** is a separate manual
default-main workflow with no inputs. It uses the same fixed isolation, archive
audit and evidence implementation as Collections; fixed entrypoints bind
reviewed lane manifests and never accept a scope selector. The existing
Collections dispatch and result contract are unchanged. All Mutato pilot workflows share
a concurrency group to avoid simultaneous pilot runs.

The Union lane measures only `src/ResulTus.Union/Union.cs` and three fixed
native `PropertyTests` facts: `EitherAndUnion_PreserveActiveCase` (fixed CsCheck
seed `0N0XIzNsQ0O2`, 256 iterations), `Union_AccessorsAndMatch_PreserveActiveCase`
and `Union_MapFirstAndSecond_PreserveOtherAlternative`. These tests use
synthetic integer values, pure arithmetic callbacks and local invocation
counters in the original property fact. Other source files, including all
serialization and Result conversion code, are outside the mutation scope; no
allocation, hostile-input, I/O or integration tests run.

The original one-test isolated proof [run 52848847167](https://github.com/sergteje/ResulTus/actions/runs/52848847167)
generated 14 mutants in that one file: **4 killed by the selected fact, 10 no
coverage, 0 survived, 0 timeout, 0 compile error, 0 ignored**. The restricted
score was 28.57%; all four covered mutants were killed. The uncovered rows are
outside the selected property test's execution paths. This is a one-file,
one-test measurement, not a package-wide result or an indication that the
ten uncovered mutations survived. The follow-up adds the two nominal native
facts to exercise the previously unvisited value access/match/map paths, while
preserving the older evidence. The independently verified follow-up
[run 52853904819](https://github.com/sergteje/ResulTus/actions/runs/52853904819)
retained the same 14-mutant catalog and directly killed all 14 with three
observed native facts (100% restricted score, not a package score).

The isolated test project compiles only the property test file and
linked `PropertyChecks.cs`. Its clone-only metadata removes unused
FluentAssertions, compiler API, Serialization and Union.SourceGenerators
references; the original repository projects and dependencies are unchanged.
The fresh graph must match the reviewed 28 restored identities and complete
55-identity audit universe. Unexpected source/configuration/graph drift stops
the lane. Each manual pilot retains its own direct activation witness and
status counts; do not aggregate their percentages or auto-import broad Stryker
selectors, and keep historical measurements separate.

### Third reviewed lane: Either value semantics

The **Mutato Either pilot (experimental, manual only)** uses the same fixed
default-main dispatch and reviewed graph/isolation, with no inputs. It measures
only `src/ResulTus.Union/Either.cs` and the three fixed native facts:
`EitherAndUnion_PreserveActiveCase` (same fixed seed and iterations),
`Either_AccessorsAndMatch_PreserveActiveCase` and
`Either_MapAndBind_PreserveOtherAlternative`. The two new facts use local
integer alternatives and pure arithmetic callbacks; the shared property
file and subtree are pinned atomically for both lanes. The existing Union
selection remains exactly its three facts; the two new Either facts are
explicitly excluded there. Neither lane measures any other source file.

The historical one-test isolated proof
[run 52856298596](https://github.com/sergteje/ResulTus/actions/runs/52856298596)
generated 16 mutants in Either.cs: **4 killed by the selected fact, 12 no
coverage, 0 survived, 0 timeout, 0 compile error, 0 ignored**, restricted
score 25%. Its catalog SHA-256 is
`1d6ac1fd968fe37753a95ff89fe0a918fcccdfd75d1ebd0445b7efdedc114732`
and retained artifact SHA-256 is
`0e2564e6f55d98c73f332891bf92cc12f910fdc96123a63e5b909ff56de769ff`.
The two additional nominal facts target the previously uncovered accessor,
Match, Map, MapLeft and Bind behaviors. The fresh independent [Either run 52859084216](https://github.com/sergteje/ResulTus/actions/runs/52859084216)
directly killed all 16 of the same catalog with the three observed facts (100%
restricted score). The separate [Union regression 52859086406](https://github.com/sergteje/ResulTus/actions/runs/52859086406)
retained all 14 direct kills and the identical prior raw report. These results
are historical one-file measurements, not package scores.
No scope expansion, package-wide score, numeric CI gate or automatic
replacement is implied by these per-file measurements.

### Fourth reviewed lane: Option value semantics

The **Mutato Option pilot (experimental, manual only)** uses the same fixed
default-main dispatch and reviewed graph/isolation, with no inputs. It measures
only `src/ResulTus.Union/Option.cs` and three fixed native facts:
`Option_PreservesActiveCase` (same fixed seed and iterations),
`Option_AccessorsAndFallbacks_PreserveActiveCase` and
`Option_BindFilterAndAlternatives_PreserveActiveCase`. The two new facts use
local integer values and pure arithmetic/constant callbacks. Both existing
Union/Either lanes retain their three exact selected facts, explicitly exclude
the two new Option facts and update the reviewed shared test subtree
atomically. Collections remains unchanged.

The historical one-test isolated proof
[run 52862405243](https://github.com/sergteje/ResulTus/actions/runs/52862405243)
generated 19 mutants in Option.cs: **5 killed by the selected fact, 14 no
coverage, 0 survived, 0 timeout, 0 compile error, 0 ignored**, restricted
score 26.32%. Its catalog SHA-256 is
`59f62826fd0f1d57ab1808a91ba8589e62d5ff7a0538bcacf19fdfc13bd14fec`
and retained artifact SHA-256 is
`5b07200c0f89b8d35f2255f42b276f05d1e153c30c35d51528c07b89fb64e4ca`.
The newly added nominal facts target the previously uncovered flags, access,
fallback, Bind, Filter and lazy alternatives. The actual catalog contained
no Zip mutation; there is no mutation-coverage claim for Zip.

The independent three-fact proof [run 52863048361](https://github.com/sergteje/ResulTus/actions/runs/52863048361)
on the frozen test source retained the identical 19-mutant catalog:
**18 directly killed, 1 survived, 0 no coverage, 0 timeout, 0 compile error,
0 ignored** (restricted score 94.74%). Its retained artifact SHA-256 is
`7d54b2684c0a9b0c5288bef01e17dc95eed5712c34d45321c29ddae8d5358247`.
The sole surviving row (ID 7, line 62, GetValueOrDefault) forces the
condition `_isSome` true. It is likely equivalent for valid public states:
Some already returns its payload; None is the default struct with a default
payload, so the two branches return the same value. This is a public-invariant
rationale, not a proof of equivalence or a reason to fabricate invalid
internal states. The tool's Survived status remains unchanged, and the score
includes that survivor.

The independent [Union regression 52863269395](https://github.com/sergteje/ResulTus/actions/runs/52863269395)
retained 14/14 direct kills with the same three selected facts, identical
catalog and byte-identical prior raw report. Artifact SHA-256:
`1fe46fbeaa0de4a1dc71534532173fe0f0ed195d5b9f75d1937f5a193ea30c1f`.
The [Either regression 52863519515](https://github.com/sergteje/ResulTus/actions/runs/52863519515)
retained 16/16 direct kills with its same three selected facts, identical
catalog and per-row coverage sets. Raw report bytes differ: for the two
factory rows (IDs 1 and 2), another already-selected fact supplied the
direct kill and the order of the identical covered-test set changed. No
other sanitized mutant fields changed. Artifact SHA-256:
`9dce5817f8f2009e3544363be0c5a8b815fb67ac6ae47b75ebe1ec228be5af47`.
All three artifacts passed independent ZIP CRC and manifest verification;
no package-wide percentage or automatic gate.

## Reviewed migration checkpoint (#409)

Mutato 0.9.15 is the preferred successor for **future explicitly reviewed,
manual, fixed-file mutation lanes**. The four accepted lanes below coexist
with the historical Stryker tooling and records. This checkpoint does not
retire Stryker, enable scheduling, modify normal CI or establish a
package-wide or ecosystem-wide score.

### Stryker configuration mapping and non-equivalence

The exact [Mutato migration guide](https://github.com/StuDevLabs/mutato/blob/159c39341e87b199a1151f1827148071c9d9e14d/web/src/content/docs/docs/migrating-from-stryker.md)
and [importer source](https://github.com/StuDevLabs/mutato/blob/159c39341e87b199a1151f1827148071c9d9e14d/src/Mutato.Cli/Setup/StrykerImport.cs)
are reviewed at the official 0.9.15 tool revision. The following is a
configuration comparison, **not an authorization to run the importer**.

| Stryker setting | Mutato correspondence / migration disposition |
| --- | --- |
| Release configuration and explicit net10.0 target | Pin the same configuration/TFM in the independently reviewed clone; no project-wide discovery at run time. |
| concurrency | Maps to workers; the accepted lanes explicitly use one worker. |
| thresholds.high / thresholds.break | Importer has corresponding threshold settings; none are used as a new acceptance gate. The low threshold has no direct mapping. |
| project | Project discovery/checking differs; each target and test project is fixed independently. |
| mutate file globs | Mechanical mapping is possible but not evidence of identical scope. No automatic import, broad glob or caller-supplied selector is used. |
| additional-timeout, mutation-level, reporters, coverage-analysis, test-runner, baseline failure option | Do not assume one-to-one mapping. Mutato's own baseline, per-test coverage, operators, host selection, reporters and timeout behavior require independent verification. |
| historical report/status and score | Keep the exact tool, commit, file and test scope. Operator sets and denominators differ; no percentage parity or cross-tool score aggregation. |

Stock Stryker 5.2.0 applies its mutation file/range filter after
instrumentation/compilation (reviewed upstream revision
`66294b6cc0c2e924fa03e974d62c09b9ed82c6da`); this was observed in the
Extensions proof's 54 out-of-scope compile errors. The accepted Mutato
0.9.15 lanes instead verify the reviewed exact file selection before
generation and require actual compiler rewrite scope plus complete
catalog/report parity. Those controls are evidence for each fixed lane,
not approval to select a package or inherit a previous verdict.

### Accepted per-file evidence

Latest verified ordinary source checkpoint
`e25255797308926931fa3a93a704cd50b68a72f7`:
[CI 52865234315](https://github.com/sergteje/ResulTus/actions/runs/52865234315)
completed 12/12 checks with 9,919 tests passed, zero failed/skipped;
[Pages 52865234225](https://github.com/sergteje/ResulTus/actions/runs/52865234225)
also passed. These are ordinary CI results, not mutation tests or mutation
coverage. Each row below refers to its own previously frozen proof source,
test allowlist and catalog; the runs are separate, not a simultaneous
package campaign.

| Fixed source file | Selected native Facts | Catalog rows | Direct killed | Survived | No coverage | Timeout | Compile error | Ignored | Accepted proof |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| ResulTus.Collections/TraversalReport.cs | 2 | 3 | 3 | 0 | 0 | 0 | 0 | 0 | [52850506019](https://github.com/sergteje/ResulTus/actions/runs/52850506019) |
| ResulTus.Union/Union.cs | 3 | 14 | 14 | 0 | 0 | 0 | 0 | 0 | [52863269395](https://github.com/sergteje/ResulTus/actions/runs/52863269395) |
| ResulTus.Union/Either.cs | 3 | 16 | 16 | 0 | 0 | 0 | 0 | 0 | [52863519515](https://github.com/sergteje/ResulTus/actions/runs/52863519515) |
| ResulTus.Union/Option.cs | 3 | 19 | 18 | 1 | 0 | 0 | 0 | 0 | [52863048361](https://github.com/sergteje/ResulTus/actions/runs/52863048361) |

The descriptive inventory is 52 catalog rows across these four distinct
files, 51 direct killed and one survivor, with zero uncovered/timeout/
compile-error/ignored rows **in these scopes only**. Do not divide or
aggregate these counts into a cross-file score; overlapping test
selections and different file coverage do not constitute a package
measurement. The Option survivor remains a tool-reported survivor with
a likely public-state equivalence rationale; no score adjustment,
fabricated state or claim of Zip mutation coverage.

### Historical Stryker and remaining decisions

Preserve [#329](https://github.com/sergteje/ResulTus/issues/329), its
configurations, workflows and evidence as separate historical scoped
experiments. The checked-in Stryker include targets Error.cs; its
accepted xUnit v2 pilot progressed from 8/10 to 10/10 direct killed
within that file only. The separate Result.cs clone-only pilot eventually
recorded 26 killed and 75 survived out of 101 tested mutants; 72 of those
survivors were async paths outside its selected xUnit v2 fixture.
Neither is a Core package baseline. The [V8 proof 52787959569](https://github.com/sergteje/ResulTus/actions/runs/52787959569)
demonstrated a genuine Core activation witness (one killed, 205 ignored)
but the workflow was red due to a discovery-log verifier mismatch. Its
Extensions result had the out-of-scope compile errors described above:
not an accepted scoped baseline or a basis for score inflation.

The historical runtime inventory reviewed in #329 was 19 packages / 181
C# files and a further six compiler packages / 44 files; these counts
are inventory, not current admitted scope or a mutation denominator.
The present checkpoint accepts three primary nominal value files of
13 compiled Union files and one of six compiled Collections files.
Other files are outside current mutation scope, unsupported or deferred,
not evaluated zero-mutant files. The serializer/Result conversion paths
and effectful, external, privacy or security behavior are excluded from
this campaign. The empty UnionAttribute provides no meaningful runtime
value behavior; the small Option/Either conversion helpers are deferred
unless a concrete consumer or assertion gap justifies a separate review.

For #409, the original Collections pilot and exact current-lane controls
are complete; configuration differences and current-file evidence are
now recorded. Wider candidate/disposition inventory is partial.
Consolidation/retirement of Stryker execution remains a separate owner
decision; no automatic broad runs, numeric gate or schedule is added.
Both #409 and #329 remain open rather than equating a successor tool's
independent evidence with completion of the historical package campaign.
