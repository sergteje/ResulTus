# EVO-702a — Safe Map code fix

Objective: offer a conservative Roslyn code fix for RESULT004 (issue #291).
Branch: feat/evo-702a-safe-map-codefix. Delivery: draft feature PR; runner: Release CI and packed compiler matrix.

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"
- S4 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Add IDE code fix with semantic safety checks and trivia preservation | S1,S3,S4 | analyzer code-fix component | Implemented; CI pending | — |
| T2: Test equivalent calls, unsafe shapes, effects, and Fix All | S1,S4 | Roslyn workspace tests | Implemented; CI pending | — |
| T3: Ship separate IDE assembly in the existing analyzer package and verify compiler selection | S1,S3,S4 | packaging and compiler matrix | Implemented; CI pending | — |
| T4: Document limits and verify applicable Arquitectura usage after release | S2,S4 | docs and consumer | Docs updated; post-release consumer pending | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: RESULT004 covers the existing shared-error Result<T> Bind diagnostic, including false-positive/non-value forms where Map is not valid. The code fix does not change diagnostic coverage. Only the canonical ResultExtensions.Bind<T,TOut> + Result<TOut>.Success(value) with a single identity-typed factory argument and simple lambda expression or single return block is eligible. Preserve explicit generic arguments, skip named Bind arguments, directives and explicit lambda return types, and speculatively rebind the rewritten Map invocation to the canonical extension and original constructed type/parameter types. Unsafe or unresolved calls receive no action. The receiver/value expressions are not duplicated; original trivia is not discarded.
- L3: Workspaces/MEF dependencies belong to a separate non-packable IDE component under the analyzer source tree for the same existing package. No runtime package graph change or new NuGet ID. The compiler-only analyzer assembly stays independent of Workspaces; both payloads use the existing versioned Roslyn 5.12 asset path and the packed compiler selection gate verifies both. Local SDK unavailable; CI is required.

- L4: Reused the ODD-only branch and synchronized to main fb8f6373435cdf684ea5a87857dc76460a264ca5. Owner notified before adding Microsoft.CodeAnalysis.CSharp.Workspaces 5.12.0 (MIT, same compiler floor); metadata-derived graph uses 23 MIT packages for netstandard2.0/net8–9 and 12 for net10–11, no matching NuGet advisory as of 2026-12-28. Transitive Workspaces.Common 5.12.0, Humanizer.Core 2.14.1, System.Composition and five constituent packages 10.0.10, plus framework support dependencies. The helper is private/non-packable; no consumer dependency or new NuGet ID. Transitive audit enabled for helper restore; actual CI required.
- L5: Initial implementation limits the action to the original canonical ResultExtensions.Bind<T,TOut> overload re-bound to Map, identity-typed factory argument, one returned expression and preserved trivia. Test matrix includes reduced/static/generic calls, multi-fix with an unsafe diagnostic, competing overloads, conversions, named and explicit lambda return forms, other result tiers, observable source text/expression trees, wrapper newline rejection, MEF discovery, one evaluation and error preservation on executing before/after synthetic programs. The packed package gate asserts exact analyzer/IDE DLLs, no runtime/nuspec deps, and stock compiler input selection plus no load errors or Workspace graph leakage. No local SDK; CI must verify compilation, restore, actual tests and package contents. Actual IDE installation and Arquitectura post-release usage not yet verified.

- L6: Initial exact feature CI [52332421278](https://github.com/sergteje/ResulTus/actions/runs/52332421278) built and restored successfully, all 97 Analyzer tests passed on each .NET 8–11 (20 new), packed consumers, all seven compiler consumers, Windows/Linux AOT and Docs passed; dependency review [52332421375](https://github.com/sergteje/ResulTus/actions/runs/52332421375) passed. The sole remaining failure was DocfxSiteConfigTests.DocfxMetadata_ShouldCoverExactlyTheShippedLibraries, once per runtime, because the new nested helper had no explicit project-name exclusion in docfx configuration. Keep the helper nested/non-packable, rename its folder to the project basename and add the exact exclusion. All runtime/fixer/test contents and dependency references are unchanged; re-run full CI with the original strict scope test.
