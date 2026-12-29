# Audit 6 validation patches (#322)

Objective: publish only Contracts 1.3.2 and Validation.FluentValidation 1.10.1, verified against the public graph. Branch: `release/audit6-validation-patches`. Delivery: reviewed release PR, new immutable batch manifest, trusted NuGet publication, exact public consumer proof and baseline maintenance. Test runner: Release CI (net8–11) and ReleaseVerification mixed/public consumers.

## Specs

- S1 — "Publica"
- S2 — "Sin tocar arquitectura ya lo haré yo o dot"
- S3 — Release only changed packages with independent SemVer, exact reviewed candidate, immutable publication receipts and public-only restores. Do not retry successful uploads or advance baselines before public verification.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Verify merged fixes, exact CI, package version/tag absence | S1,S3 | Read-only checks | Done | 84b11bd |
| T2: Stage patch versions + changelogs and one new manifest | S1,S3 | Release PR | Implemented; CI pending | release PR |
| T3: Verify mixed candidate/public consumers, publish and prove exact public packages, tags and releases | S1,S3 | Release CI | Pending | — |
| T4: Advance applicable baselines after public proof and record evidence | S1,S3 | Maintenance PR | Pending | — |

## Log

- L1 — "Publica"
- L2 — #320/#321 resolved #317–319; exact [main CI 52432270727](https://github.com/sergteje/ResulTus/actions/runs/52432270727) 12/12 passed, 9,025 Release test executions across net8–11, zero failures, including 57 new regression cases. [Pages 52432270651](https://github.com/sergteje/ResulTus/actions/runs/52432270651) passed. Comparing the previous verified release checkpoint 45515f0 with 84b11bd changes source files in only two packages. Neither patch adds public API or changes dependencies; retain other package versions and current public baselines during publication.
- L3 — Direct NuGet flat-container indexes confirm Contracts 1.3.1 and Validation.FluentValidation 1.10.0 are latest and neither requested patch is present; exact candidate archive endpoints returned HTTP404. Both corresponding Git tags absent after fetching all tags. The two packages depend on already available core/Validation versions, not on each other. A new manifest authorizes exactly the two patches. Release workflow rechecks absence, runs exact CI and mixed public graph preflight before OIDC; after Created, only read-only verification recovery is permitted. No direct tag manipulation, duplicate publication or changes in Arquitectura.
