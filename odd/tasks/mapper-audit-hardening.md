# Mapper audit hardening

**Objective.** Resolve R04, R12 and R16 (issues #169, #177 and #181) without changing the
published attribute API or the ordinary non-recursive mapping path.
**Branch.** `fix/mapper-audit-hardening`
**Delivery.** One reviewed patch PR; Independent SemVer release stays with the owner.
**Test runner.** `dotnet test tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj -c Release`.

## Specs

**S1 (R04).** "Support identity/cycle tracking for constructible targets or fail in a controlled,
documented manner for unsupported cycles. Test actual self-cycle, mutual cycle, repeated references
and acyclic path. Preserve normal fast path and define graph semantics; no unapproved numeric
benchmarks."

**S2 (R12).** "Use reliable known count or safe materialization/resize; validate actual lengths and
avoid unwanted default slots. Tests custom enumerable with misleading Count, unknown size, standard
collection and array, no unapproved benchmarks."

**S3 (R16).** "Document and pin existing behavior with a regression test unless maintainer explicitly
chooses a breaking policy. Consider a clear fail-safe option only if needed; avoid changing
published behavior silently. Require coherent changelog/package decision."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | inline | done | this commit |
| T2 | S2, S3 | inline | done | this commit |
| T3 | S1, S2, S3 | inline | in review | this commit |

## Log

**L1 - Owner request (2026-12-25).** "Comienza creando las issues y pr de ResulTus, cuando hayamos
finalizado ResulTus, pasaremos a actualizar los nugets y en arquitectura y crearemos las issues y
PRs de arquitectura".

**L2 - Implementation.** The helper graph passes a per-call reference-identity context only for
recursive type pairs and callers that reach them. Constructor and init/required assignments run
before registration; mutable members follow registration. Unsupported in-progress re-entry fails
explicitly. Array mapping does not use arbitrary Count members and trims/grows counted collections
as necessary. Converted-key collisions preserve last-write behavior. No public API or version
change in this PR.

**L3 - Local verification.** Release Mapper tests passed 88/88 on each of net8.0, net9.0,
net10.0 and net11.0 (352 executions, no failures or skips); builds were warning-free. The
regressions cover graph identity, unsupported cycles, counted and unknown-length enumerables,
nullable collections, nested arrays and converted key collisions. No numeric benchmarks were
executed; repository-wide build, AOT, snippet and compatibility gates remain part of PR CI.

**L4 - Review hardening.** Graph call placeholders use NUL-delimited internal sentinels (not
C# comment-shaped text), validate helper references and assert no sentinel reaches generated
source. A consumer fixture preserves comment-shaped and NUL-delimited string values while mapping
a real cycle. Release suite now passes 89/89 on each supported TFM (356 executions).
