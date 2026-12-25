# Verify public package availability after publishing

Objective: distinguish new uploads, identical duplicates, conflicts, delayed indexing and partial release failures.
Branch: `ci/public-nuget-verification`. Delivery: separate PR for #122; no publication.
Test runner: `dotnet run --project scripts/ReleaseVerification -c Release -- self-test`, Release CI.

## Specs

Owner request: "Sigue con el resto de issues y pr que están en el chat de ResulTus" — issue #122.

- **S1** — "Distinguish created, already present and verified, conflicting, pending indexing, timeout and mirror failure in the Actions summary."
- **S2** — "Do not fall back to another version, local feed or warm cache. Verify expected metadata and define how to handle insufficient evidence."
- **S3** — "Verification uses no publishing credentials. Document safe verification-only retries without moving tags, overwriting releases or repeating unrelated pushes."
- **S4** — "Validate success and failure paths without a live publication. Include clear recovery instructions for partial success, delayed indexing and inconsistent existing versions."

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1–S2 | inline | implemented | this commit |
| T2 | S3 | inline | implemented | this commit |
| T3 | S4 | inline | offline self-tests passed | this commit |

## Log

### L1 — owner request (verbatim)

> Sigue con el resto de issues y pr que están en el chat de ResulTus

### L2 — design

Keep the privileged NuGet push and mirror jobs checkout-free, and separate their permissions.
The read-only public verification job compares the manifest and all uncompressed file contents
except the NuGet repository signature, polls with bounded retry/backoff, and restores/builds a
minimal consumer outside the source tree from the public registry only. It also checks the
cached exact-version archive. A public conflict blocks mirroring, and a partial upload/mirror
failure blocks creation of the GitHub release. Public verification can be repeated independently.

### L3 — validation

Local SDK 11.0.100 compiled the verifier in Release with 0 warnings and 0 errors. Offline
fake HTTP, archive identity/content, cancellation, status and isolated restore graph tests passed.
A read-only smoke using the previously published Resilience 1.1.1 and Analyzers 1.9.0 archives as fixtures passed exact public download, fresh restore and the corresponding consumer. No live package publication, tag operation or merge performed. Full CI is the PR gate.
