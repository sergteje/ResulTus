# Release audit hardening — RT-009, RT-010, RT-011, RT-012

**Objective.** Strengthen the package-specific release workflow without changing public APIs,
package versions, or publication destinations.
**Branch.** `ci/release-audit-hardening`
**Delivery strategy.** One reviewable draft PR; release-tag creation, merge and actual publication
remain at the owner's discretion.
**Test runner.** Release CI and YAML/shell structural validation. An actual publication is not
a test to run against the production feeds.

## Specs

**S1** — Owner request: "Venga comienza por las issues, cada una a resolver en una PR o como consideres".
Address #92: separate read-only verification and pack from the publication and release creation
permissions; upload/download immutable artifact ID and check file digests.
**S2** — Same owner request, #93: require the tag to point to a main ancestor and run the complete
existing CI gates at that commit before pack/publish.
**S3** — Same owner request, #94: pin all external workflow actions to verified full SHAs, retaining
version comments and the existing weekly Dependabot updates.
**S4** — Same owner request, #95: explicitly install SDK/runtime lines for the four supported TFMs
on the release pack runner, and list the installed versions.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S4 | inline | implemented, review pending | this commit |
| T2 | S3 | inline | implemented, review pending | this commit |
| T3 | S1–S4 | inline | validation pending in GitHub CI and release rehearsal | this commit |

## Log

**L1 — Owner request (verbatim).** "Venga comienza por las issues, cada una a resolver en una PR o como consideres"

**L2 — Decision.** Issues #92–#95 touch the same workflow and action references; group them to keep
the job graph, artifact handoff and pins consistent. Retain the package-specific tag format,
existing Trusted Publishing policy/workflow filename, symbols, and GitHub Packages mirror. Run
the CI jobs as a reusable workflow at the release tag. The tag ancestry gate is supplementary
to owner-controlled tag rules and protected changes to workflows.

**L3 — Evidence.** The action tags were resolved against their upstream GitHub commit records.
Static checks passed: unique YAML keys, pinned action SHAs, required job dependencies, least-privilege permissions, four runtime lines, artifact IDs and SHA-256 verification, and Bash syntax. No production tag was pushed
and no package was published; GitHub workflow execution and the Trusted Publishing handshake still
require an authorized release.
