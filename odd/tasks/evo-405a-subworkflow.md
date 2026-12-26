# EVO-405a — Sequential reusable subworkflows (#259)

**Objective.** Compose a built same-state plan into the enclosing execution without a second terminal policy or rollback.
**Branch.** `feat/evo-405a-subworkflow-259`
**Delivery.** Independent additive change, version coordinated in the release batch.
**Test runner.** `dotnet test tests/ResulTus.Workflow.Tests/ResulTus.Workflow.Tests.csproj -c Release`

## Specs

**S1.** "Add explicit reusable same-state subworkflow composition that participates in the existing compensation stack without double recovery, preserving ordering, cancellation, immutable builder and existing semantics."

**S2.** "Scope sequential only; no parallel, loops or observers yet."

**S3.** "Roadmap: EVOLUTION.md; ODD, tests and docs required. No dependency additions."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | this commit |
| T2 | S1, S3 | inline | done | this commit |

## Log

**L1 — Issue #259 (2026-12-26).** "Add explicit reusable same-state subworkflow composition that participates in the existing compensation stack without double recovery, preserving ordering, cancellation, immutable builder and existing semantics. Scope sequential only; no parallel, loops or observers yet.

Roadmap: EVOLUTION.md; ODD, tests and docs required. No dependency additions."

**L2 — Decision.** `ThenWorkflow` copies references to immutable nodes into either builder's node list; no nested execution, no new stack, and no new runtime node type. Terminal policies on the supplied plan are rejected at configuration time. Existing enclosing policies continue to govern cancellation and compensation, including nested branches. Reuse and snapshots, failure inside/outside, compensation failures, skipped recovery, cancellation with/without exceptional cleanup and policy guards are covered by the focused suite.
