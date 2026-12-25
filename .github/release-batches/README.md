# Explicit batch release manifests

The existing single-package tag workflow is unchanged in purpose. To publish several
new versions from the **same reviewed commit**, include one new, uniquely named JSON
manifest in the version/changelog PR. Do not edit, remove, or reintroduce an earlier
manifest. Merge only when publication is authorized, and keep main on that commit until
the release preflight has completed. Ordinary merges do not trigger batch publication.

A manifest is an array of 1–25 exact package release tags, in dependency order.
For example (illustrative versions only; do not commit an example JSON file):

```json
[
  "ResulTus-v1.2.3",
  "ResulTus.Extensions-v1.2.3"
]
```

Include only versions actually declared by their committed projects, with nonempty
version-specific changelog sections. Put a selected dependency or compiler companion
before its dependent. An unselected prerequisite must already be public at its declared
version. No manifest may reuse a package ID, existing package tag, or public version.

The push of the newly introduced manifest to main authorizes the exact event SHA.
Release first runs the full CI gate once, then selects the exact immutable,
consumer-verified feed from that run, checks every candidate's identity, skills, notes,
dependency order and prerequisites, and stores the candidate and plan digests. Nothing
from a different run, branch or latest package versions is substituted.

The existing NuGet Trusted Publishing identity remains the same workflow file,
`release.yml`. A separate credentialed job (no checkout, restore/build or consumer
execution) uploads candidates in reviewed order. An exact Created receipt is required;
for selected prerequisites it waits for the registry's version index before proceeding.
Each attempted upload, including a failed/duplicate receipt, gets separate read-only
content comparison and public consumer restore. A dependent is not started after a
failed, duplicate or unrecognized prior upload. GitHub Packages mirroring and final
release/tag creation require the **entire** batch to pass public verification. Tags are
created at the exact SHA with the run's scoped `GITHUB_TOKEN`, never moved or deleted.
A tag created by this token does not launch a second Release run.

Trusted Publishing is bound to the workflow file, repository and (optionally) branch
and environment by its NuGet.org policy. The main-ref batch path uses the same
exchange action and filename as the tag path; live acceptance for a particular
account's policy cannot be tested offline. If the policy rejects this path, use the
original individual package-tag workflow. Do not broaden an account policy or add a
long-lived credential to make batching work. See the [NuGet policy documentation](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
and [GitHub token trigger documentation](https://docs.github.com/en/actions/concepts/security/github_token).

## Recovery

- **Preflight fails:** nothing was uploaded or tagged. Diagnose the manifest; do not
  modify or replay it to trigger publication. Use a fresh approved manifest with the
  correct exact versions, or individual tag releases.
- **Batch upload or index wait fails:** successful packages may already exist on
  NuGet.org, but **no batch tags or GitHub releases have been created**. Inspect the
  per-package receipt artifact and public-verification jobs. Do not blindly retry the
  publishing job. Recover individual packages with the original immutable candidate
  and exact public-content verifier (see `scripts/ReleaseVerification/README.md`);
  use the existing standalone tag workflow on the original release SHA for missing
  or already-present-but-verified versions, never overwrite a package or tag. A
  conflicting published archive requires investigation/new version, not re-publication.
- **Public verification fails:** the upload receipt alone is not public proof. Retry
  failed read-only verification jobs against the same staged artifact, without another
  upload. If the publishing job failed, recover using the previous bullet.
- **Mirror or final release fails:** retry only the failed mirror/finalization jobs.
  The finalizer accepts its existing exact-SHA lightweight tag on a retry and refuses
  any other reference; it does not force-update or delete a tag. An existing published
  GitHub release for that exact tag is retained.

The batch publisher is bounded to 55 minutes (short-lived NuGet API key); a long
indexing outage stops the remaining uploads instead of granting broader or longer
credentials. The C# manifest and staging fixtures run offline via the existing Release
verification self-test and never request an OIDC token or upload anything.
