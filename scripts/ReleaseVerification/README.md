# Verify a published ResulTus package

The tag-driven Release workflow first verifies and packs the exact tagged candidate, then
publishes the NuGet package and symbols with Trusted Publishing. The read-only `verify-public`
job runs even on a partial NuGet push failure. It polls the exact normalized ID/version
on the official NuGet.org flat-container endpoint (up to 12 requests, a ten-minute deadline,
bounded exponential backoff; honors longer `Retry-After` subject to that deadline). A 404
is pending indexing, not successful publication; a timeout or conflicting archive is a failure.

The job checks the manifest identity and repository commit if present, and compares SHA-256
of every uncompressed ZIP file except NuGet's repository signature `.signature.p7s` (directory
entries are ignored). It does not claim that the signed public archive has the pre-upload
file digest or that the public package itself is covered by the build attestation. When
repository commit metadata is absent, exact file content is the evidence; the summary
explicitly says commit metadata is missing. Unexpected changes or insufficient identity/content
evidence fail closed. Our current packages fit the 64 MiB response limit; unusually large
packages would require reviewing that bound.

The verifier then restores a fresh project outside the repository from **NuGet.org only**:
exact `[version]`, cleared sources/fallback folders, new global packages and HTTP cache
directories, no HTTP cache reuse. The archive endpoint can become available before the version
index used by restore. Only after matching the public archive, a restore failure containing
exclusively `NU1102` for the exact target ID and version is retried up to eight total attempts
with exponential backoff capped at 60 seconds, within the ten-minute consumer deadline. Each
attempt starts with clean restore caches and assets. Missing companions, unrelated errors,
conflicting packages and failed build/run checks remain failures. It checks the package graph
and the actual cached archive again, rejecting non-package libraries in the resolved graph. A
minimal runtime consumer loads the library and exported type metadata where no explicit
behavior fixture is required; separate compiler consumers exercise generated APIs (SDK 11)
or require the deliberate RESULT001 analyzer diagnostic. Generator/analyzer companions, where necessary, are pinned to their
declared version at the tagged commit; an unavailable required companion is a restore failure,
not permission to substitute a newer public package. Deeper behavior, all TFMs and AOT
remain the responsibility of the immutable packed-consumer gates before publication.

### Shared behavior probes for dependency-sensitive integrations

The batch preflight executes these same SDK 11/net11.0 consumers before requesting publication
credentials, using only the selected candidate overlay plus NuGet.org. Post-publication
verification executes the identical probes against NuGet.org alone. The fixture sources
also run on SDK 11/net8.0 in the isolated all-candidate CI gate, with no repository project
references:

| Package | Runtime behavior | Dependency selection |
| --- | --- | --- |
| Contracts | Fluent success/failure, nested typed context and issue path/code | Only primary exact reference |
| Contracts.Mediator | Direct typed pipeline: ordered composite validation, short-circuit, handler success and cancellation | Only primary exact reference; no generator companion to accidentally raise the transitive dependency floor |
| Validation.FluentValidation | Native ruleset selection, ordered typed async issues, successful instance identity and pre-cancelled empty list | Only primary exact reference |

The Contracts.Mediator generated-pipeline case additionally continues to run in isolated
all-candidate CI with its required Mediator generator companion. The combined candidate
matrix continues to test multiple installed generators and all four supported TFMs. Unselected
internal dependencies in the mixed/public probe are resolved by NuGet from the actual
declared package ranges, including an older minimum when available; the verifier must not
pin a newer dependency to force success. See the [packed consumer gate](../PackedConsumers/README.md)
for dependency floor and API coverage.

The known broken Contracts 1.3.0 graph (compiled against core 1.9.0, transitive public
Validation 1.9.0 permitted core 1.8.0) is not a supported combination; corrected Contracts
1.3.1 and Contracts.Mediator 1.2.1 were published through the corrective release in #313.
Do not infer compatibility with arbitrary older packages, lower a declared minimum, or
republish them: a failing permitted graph requires explicit package/release review.


The GitHub Packages mirror runs only after successful NuGet upload **and** public proof. This
prevents an existing conflicting NuGet package from being silently mirrored. The mirror has
only package-write permissions, and the final GitHub release requires both jobs to succeed.

## Actions summary and recovery

- **Created and verified:** the main NuGet push emitted a Created response and the public package
  and consumer passed. The NuGet upload step still reports errors including symbols; the mirror outcome is separate.
- **Already present and verified:** the main push reported a conflict skipped as a duplicate,
  and the exact existing public package proved equivalent. Not a new publication.
- **Publicly verified, upload receipt inconclusive:** the package was verified but the push
  output was not a recognized main-package receipt; do not infer creation from a successful exit.
- **Conflict:** the package manifest/contents do not match the candidate. Stop. Never overwrite,
  move or delete a tag or attempt re-publication; investigate and publish a new version if required.
- **Pending indexing or timeout:** confirm the candidate and original upload receipt; verification
  can be retried read-only without publishing again.
- **Consumer failure:** check required dependency/companion visibility and restore/build output.
  A visible package alone is not proof of an installable package.
- **Mirror failed:** the NuGet package can already be verified. Rerun the failed mirror job (and
  its dependent release job), not the NuGet publish job. If the NuGet/symbol push itself failed,
  investigate its exact status first; do not treat read-only proof as evidence the symbols succeeded.

For a **verification-only** retry, download the original candidate artifact from the release run,
verify `SHA256SUMS`, check out the exact tagged commit and execute:

```bash
dotnet run --project scripts/ReleaseVerification -c Release -- verify \
  /path/to/ResulTus.Example.1.2.3.nupkg ResulTus.Example 1.2.3 \
  <full-commit-sha> unknown skipped skipped
```

Replace the placeholder identity/commit with the actual candidate values. The last three
arguments represent the known original receipt (`created`, `already-present`, `unknown`) and
NuGet/mirror step outcomes; they are labels, not proof. This command has no publishing
credentials, does not create releases, and never modifies a tag. Do not retry a release
workflow from the beginning merely to check availability. Artifacts expire; without the
original verified candidate, do not claim that the public bytes match that candidate.

## Approved batch manifests

A reviewed PR can add a single new manifest under `.github/release-batches/`. This runs
the same gates once against the manifest's exact main commit, stages the immutable feed,
publishes new versions in dependency order and runs this public proof separately for
each attempted package. Existing tags and versions are not authorized by a new batch. Exact per-package
proof and mirror artifacts allow successful siblings to finalize independently. A dependent
also requires exact proofs of all selected transitive prerequisites; on a partial failure
do not re-upload any Created version.
See [manifest format, security boundary and partial-failure recovery](../../.github/release-batches/README.md).
The original tagged-release workflow remains available independently.

## Offline validation

```bash
dotnet run --project scripts/ReleaseVerification -c Release -- self-test
```

CI runs this dependency-free C# fixture against fake HTTP responses and archives, including
404 then success, permanent 404, 429 with Retry-After, transient 503, signed archive
equivalence, conflicting identity/content, cancellation, duplicate/partial push summaries,
positive/negative exact isolated restore graph checks (including an injected project library),
shared fixture preparation in both mixed and public-only modes, and scripted restore-only index lag,
clean retries, persistent absence, unrelated/mixed diagnostics and cancellation, and batch
manifest identity, dependency/companion order, transitive proof closure, immutable staging bytes and missing
notes/skill validation. It does not perform a live
publication or use network credentials.
