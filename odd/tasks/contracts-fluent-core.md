# Contracts 0.3.0 — Fluent core
Branch: `feat/contracts-fluent-core` from `docs/contracts-validation-spec` (`f55b72d`); delivery: `ask-on-risk` (forecast: ~1,000 authored lines, generated API snapshots excluded).
Runner: `dotnet test ResulTus.slnx -c Release`; focused Contracts tests on `net10.0`.

## Specs

- **S1** — `odd/specs/contracts-validation.md`, CV-3–CV-7, CV-10–CV-13, CV-15 and CV-21–CV-27 in the 0.3.0 slice. “GIVEN `RuleFor(x => x.Request.Email).NotEmpty()`” → “the issue field MUST be `Request.Email` and the default code MUST be `Contract.NotEmpty`”. For a computed getter, accept `RuleFor(x => x.Name.Trim(), propertyName: "Name")`; without an explicit path, fail at construction. Keep existing interfaces and generated validators unchanged.
- **S2** — CV-30–CV-34, CV-36–CV-37, CV-40–CV-42 and CV-44–CV-45 in the 0.3.0 slice: “rules `NotEmpty`, `NotNull`, `Length`/`MinimumLength`/`MaximumLength`, `EmailAddress`, `Matches`, comparisons/`Equal`/`NotEqual`, `Must`/`MustAsync`, modifiers `WithMessage`/`WithErrorCode`/`OverridePropertyName`, condition `When`/`Unless` per rule”. Keep nested composition and custom rules out of this slice.
- **S3** — CV-14 and CV-60–CV-63 as applicable to 0.3.0: “DI-constructed validator support through existing registration helpers, API snapshot, docs and tests. Exit: AOT smoke passes; zero reflection; ApiCompat snapshot updated.” Use the published baseline according to the versioning policy; do not publish from this task.

## Tasks

- T1 | S1, S2 (rule execution) | inline, sequential foundation; no writer trigger | behavior verified; native assessment pending | RED CS0246/CS0103; GREEN 14 focused, 53 per TFM before added probes
- T2 | S2 (rule catalog and templates) | inline, depends on T1 | pending | —
- T3 | S3 | inline, depends on T1 and T2 | pending | —

## Log

- L1 — Pues comencemos con el 1
- L2 — Ruta explícita (Recommended)
- L3 — Start with the 0.3.0 slice. Continue locally from the approved specification branch; no push, PR, merge, or release requested.
- L4 — `dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release -f net10.0 --filter FullyQualifiedName~FluentContractValidationTests`: RED for missing fluent types; GREEN 12 tests. Contracts suite: 53 tests passed each on net8.0, net9.0, net10.0 and net11.0. `dotnet run --project scripts/ApiSnapshot -c Release -- --write` succeeded. Existing validation interfaces and generators were not changed.
- L5 — T1 risk: item 4 (rule-configuration freeze coordinates the first concurrent validation calls; async rules are evaluated in declaration order).
- L6 — Independent verifier: 30/30 isolated behavior probes and clean four-target library build; no T1 blockers. Added the isolated-cancellation and pre-cancelled-token probes to the suite (14/14 focused). Clarified conditions and member-access paths in docs without altering the runtime. ApiCompat: 19/19 on net10.0.
