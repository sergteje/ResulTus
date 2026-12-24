# Contracts validation through 1.0.0
Branch: `feat/contracts-1.0` from foundation `9cfa9b5`; delivery: `ask-on-risk` (forecast: >1,000 authored lines, generated API snapshots excluded).
Runner: `dotnet test ResulTus.slnx -c Release`; focused Contracts tests on `net10.0`.

## Specs

- **S1** — `odd/specs/contracts-validation.md`, CV-3–CV-7, CV-10–CV-13, CV-15 and CV-21–CV-27 in the 0.3.0 slice. “GIVEN `RuleFor(x => x.Request.Email).NotEmpty()`” → “the issue field MUST be `Request.Email` and the default code MUST be `Contract.NotEmpty`”. For a computed getter, accept `RuleFor(x => x.Name.Trim(), propertyName: "Name")`; without an explicit path, fail at construction. Keep existing interfaces and generated validators unchanged.
- **S2** — CV-30–CV-34, CV-36–CV-37, CV-40–CV-42 and CV-44–CV-45 in the 0.3.0 slice: “rules `NotEmpty`, `NotNull`, `Length`/`MinimumLength`/`MaximumLength`, `EmailAddress`, `Matches`, comparisons/`Equal`/`NotEqual`, `Must`/`MustAsync`, modifiers `WithMessage`/`WithErrorCode`/`OverridePropertyName`, condition `When`/`Unless` per rule”. Keep nested composition and custom rules out of this slice.
- **S3** — CV-14 and CV-60–CV-63 as applicable to 0.3.0: “DI-constructed validator support through existing registration helpers, API snapshot, docs and tests. Exit: AOT smoke passes; zero reflection; ApiCompat snapshot updated.” Use the published baseline according to the versioning policy; do not publish from this task.
- **S4** — `odd/specs/contracts-validation.md`, 0.4.0 and CV-35, CV-38, CV-43, CV-50–CV-55: “`RuleForEach`, `ChildRules`, `SetValidator`/child validators (sync and async), collection-level rules, `Custom`/`CustomAsync`, validator-level `When`/`Unless`, cross-property condition expressions, nested/collection path parity with attribute validators, tests for prefix and cancellation propagation.”
- **S5** — 0.5.0 and CV-61: “`IsInEnum`, `IsEnumName`, `PrecisionScale`, `Matches` predicate overloads as needed”, “`RuleSet`, message localization/message-provider hook, testing helpers (CV-61), documentation of default messages/codes and FluentValidation migration map, performance/allocation check of the fluent path.”
- **S6** — 1.0.0: “API freeze for `ResulTus.Contracts`/`.SourceGenerators`/`.Mediator`, finalized parity matrix against FluentValidation for the supported rule set, stable diagnostics/messages/codes, migration guide for Arquitectura (Weather → Auth → DataTable) and removal plan”. Publication and edits in the consumer repository are separate.

## Tasks

- T1 | S1, S2 (rule execution) | inline, sequential foundation; no writer trigger | done (verified; native collection blocked in original worktree) | `9cfa9b5`
- T2 | S2 (rule catalog and templates) | inline, depends on T1 | done; catalog, templates and tests | pending commit
- T3 | S3 | inline, depends on T1 and T2 | done; DI test, AOT smoke, API snapshot, version/docs | pending commit
- T4 | S4 | inline, depends on T2 | done; nested, collections, custom, conditions, generated parity | pending commit
- T5 | S5 | inline, depends on T4 | done; enum/precision/dynamic rules, RuleSet, provider, Testing helpers, migration map, benchmark | pending commit
- T6 | S6 | inline, depends on T3–T5 | done locally; 1.0.0 versions, docs, package gates; consumer migration guide delivered | pending commit

## Log

- L1 — Pues comencemos con el 1
- L2 — Ruta explícita (Recommended)
- L3 — Start with the 0.3.0 slice. Continue locally from the approved specification branch; no push, PR, merge, or release requested.
- L4 — `dotnet test tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj -c Release -f net10.0 --filter FullyQualifiedName~FluentContractValidationTests`: RED for missing fluent types; GREEN 12 tests. Contracts suite: 53 tests passed each on net8.0, net9.0, net10.0 and net11.0. `dotnet run --project scripts/ApiSnapshot -c Release -- --write` succeeded. Existing validation interfaces and generators were not changed.
- L5 — T1 risk: item 4 (rule-configuration freeze coordinates the first concurrent validation calls; async rules are evaluated in declaration order).
- L6 — Independent verifier: 30/30 isolated behavior probes and clean four-target library build; no T1 blockers. Added the isolated-cancellation and pre-cancelled-token probes to the suite (14/14 focused). Clarified conditions and member-access paths in docs without altering the runtime. ApiCompat: 19/19 on net10.0.
- L7 — Si está incompleto complétalo haz todas las tareas hasta estar en la 1.0.0
- L8 — Preserve the original checkout at `9cfa9b5` and its granted native review (`review-9c72f499b3f24823`, no foreground collection available). Continue local implementation in the `contracts-1.0` worktree. SnippetGate for T1: 241/241.
- L9 — Cuando esté todo en 1.0.0 PR merge main etc
- L10 — T5 decisions: CV-52 collection ChildRules uses `RuleForEach` because C# cannot infer the element type from an untyped `ChildRules` lambda when `RuleFor` binds the collection type; CV-61 testing helpers live in `ResulTus.Testing` to preserve the 25-package family. Both updated in `odd/specs/contracts-validation.md` before implementation.
- L11 — Gates observed on `feat/contracts-1.0`: `dotnet build ResulTus.slnx -c Release --no-restore` 0 warnings/0 errors; focused Contracts/Tests/Mediator/Testing tests pass; full `dotnet test ResulTus.slnx -c Release --no-build --no-restore` exit 0; coverage gate 98.35% Contracts, 96.15% Testing; ApiCompat 19/19 per TFM; SnippetGate 247/247 blocks; DocFX 0 warnings/0 errors; `dotnet pack` produced Contracts 1.0.0, Contracts.Mediator 1.0.0, Contracts.SourceGenerators 1.0.0, Testing 1.9.0; trimmed AOT smoke passed; Native AOT link failed locally because `advapi32.lib` is absent from this machine's Windows SDK (CI owns the native proof); `dotnet run ... --filter '*ContractFluentBenchmark*'` measured success 232.6 ns / 272 B and failure 535.1 ns / 1,104 B, recorded in `docs/performance.md`.
- L12 — T2–T6 risk: item 3 (public fluent surface and package version contract) and item 4 (per-call condition cache and synchronous/async nested child mode). Native review collection is blocked by the runtime's lack of grouped foreground reviewer execution; PR/merge follows the owner's L9 instruction.
