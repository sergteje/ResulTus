# Recover a fully published batch without another NuGet push

This directory accepts a new, reviewed JSON manifest on `main` to resume a batch that
already **successfully created every public package and uploaded its symbols**.
The recovery workflow has no NuGet OIDC login, no NuGet publish job and no permission
to attest or obtain an identity token. Do not retry the original publication job.

The manifest is a JSON object with exactly these string fields:

- `run`: original Release workflow run ID.
- `attempt`: original run attempt.
- `sha`: original exact main commit (40 lowercase hexadecimal digits).
- `candidate`, `receipts`: original immutable artifact IDs.
- `candidateDigest`, `receiptsDigest`: the original artifact digests reported by GitHub,
  including the `sha256:` prefix.

Retrieve them from the original run's GitHub Actions artifact metadata before expiration.
The gate independently verifies the run repository, workflow path, event, main source SHA,
successful validation/packing/publication, attempt, artifact IDs, names, SHA256 metadata,
expiry and source ancestry. It checks every staged file digest and requires all planned
packages to have the original successful Created receipt. Partial publication is not
eligible for this automatic recovery: follow the release-batches recovery guidance
instead.

Approve and add one previously unused JSON file in this directory, without a batch
publication manifest in the same push. The recovery gate checks the exact new main commit;
do not advance main until it finishes. It re-seals the original artifact files, verifies
public package content and exact isolated consumer using the original commit's verifier,
and requires each package's own and selected prerequisite proofs before mirroring and
creating the tag/release on the original SHA. Tags are never rewritten. GitHub Packages
mirroring may be retried; no new public NuGet upload occurs. Existing correctly targeted
tags/releases are accepted for retry. A failed gate grants no mirror/tag access.

If the source artifacts have expired, stop and investigate; rebuilding from source is not
proof of the exact package originally uploaded. Never re-upload a Created version.
