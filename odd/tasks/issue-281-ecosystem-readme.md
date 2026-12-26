# Evolved ecosystem landing page

Objective: present the current 25-package functional and Railway Oriented Programming ecosystem in the bilingual root README. Branch: docs/ecosystem-readme-281. Delivery: documentation-only PR, no release. Runner: repository SnippetGate, CI and Docs Pages.

## Specs

- S1 — "Ah por cierto creo que después de como ha evolucionado ResulTus el readme principal debería de cambiar no?"
- S2 — "Muéstrame un ejemplo de tu propuesta de readme en castellano"
- S3 — "Lo de las descargas etc nuget docs si lo puedes mejorar mejor y el logo tiene que estar presente claro"
- S4 — "Y si se pueden meter más insignias mete las que consideres"
- S5 — "De acuerdo adelante"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inspect both README files and published package/compatibility contracts | S1/S2 | inline | Done | 681a2a2cd1adea26e34564bca4c32d21af5eec35 |
| T2: Draft bilingual landing pages, identical examples, grouped 25 package links | S1/S2 | inline | Prepared | PR |
| T3: Retain prominent theme-aware branding and improve badges and links without misleading aggregate metrics | S3/S4 | inline | Prepared | PR |
| T4: Compile both languages' snippets, run CI/Docs and confirm owner-approved exact merge | S5 | CI | Pending | — |

## Log

- L1: "Ah por cierto creo que después de como ha evolucionado ResulTus el readme principal debería de cambiar no?"
- L2: "Muéstrame un ejemplo de tu propuesta de readme en castellano". Owner approved the direction of the Spanish landing preview and later explicitly approved implementation.
- L3: "Lo de las descargas etc nuget docs si lo puedes mejorar mejor y el logo tiene que estar presente claro"; "Y si se pueden meter más insignias mete las que consideres". Preserve both existing light/dark logo assets, put them first, and label version/downloads as core-only. Add verified runtime/compiler package requirements, 25-package count, AOT sample evidence, and GitHub stars; keep CI, docs and license. Each catalog entry links to its own README and exact NuGet identity.
- L4: Scope restricted to root README.md and README.es.md plus this ODD record. All 25 public package identities verified in prior release acceptance #276; 50 relative Markdown file targets checked on exact main and both logo blobs confirmed. Three C# fences identical between languages, source signatures checked for Ensure, RequireValue, direct BindAsync, TryResultAsync and RecoverResultAsync. SnippetGate compilation and CI remain required; no version, manifest, dependency, API, changelog, module detail or package release changes.
