# EVO-701b — Provably unconsumed local results

Objective: address issue #290 with conservative semantic flow analysis for local Result values.
Branch: feat/evo-701b-unconsumed-local. Delivery: feature PR. Runner: Release CI (no local SDK).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "Hay que hacer todas las issues y PRs"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Introduce RESULT010 without changing RESULT001–009 | S1,S3 | analyzer | Implemented; prior full CI passed; renewed CI pending | — |
| T2: Cover unread locals, immediate overwrites and safe exclusions | S1,S3 | analyzer tests, packed consumer | Implemented; prior full CI passed; renewed CI pending | — |
| T3: Verify CI and applicable consuming scenario | S2 | CI and consumer | Prior CI passed; renewed CI and post-release consumer pending | — |

## Log

- L1: "Hay que hacer todas las issues y PRs"
- L2: Issue #290. Keep the existing expression-statement check untouched. Add informational RESULT010 (escalatable via editorconfig) so existing warnings do not break builds. Detect invocations/awaits producing Result into a non-ref block local that is never read, or whose next statement unconditionally overwrites it before any read of the previous value. Ignore captured/address-taken locals, explicit discard, argument/return/guard reads, and uncertain control-flow. A conservative initial rule intentionally does not infer reachability across branches/loops or diagnose arbitrary assignment chains. Use Roslyn data-flow analysis once per candidate block, with a second expression-region analysis only for immediately adjacent overwrites.

- L3: Added the analyzer, descriptor and opt-in severity escalation, public regression tests, compiler package probe, and package/root documentation. Full CI and consumer acceptance remain pending; no performance claim.

- L4: Previous branch CI [52165461223](https://github.com/sergteje/ResulTus/actions/runs/52165461223) passed all 12 jobs including packed/compiler consumers, Windows/Linux AOT and Docs; dependency review [52165461211](https://github.com/sergteje/ResulTus/actions/runs/52165461211) passed. All 18 official checks passed including CodeQL and GitGuardian. Analyzer tests 77/77 passed on each .NET 8, 9, 10 and 11. Forward synchronization with current main preserves the approved conservative analysis; renewed combined CI required. Actual Arquitectura consumer verification remains post-release. No local SDK or absolute performance claim.
