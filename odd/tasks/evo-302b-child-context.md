# EVO-302b — Child validation context

Objective: propagate caller context and culture through fluent child and collection validation (issue #293).
Branch: feat/evo-302b-child-context. Delivery: draft feature PR. Runner: Release CI (no local SDK).

## Specs

- S1 — "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- S2 — "Venga pues adelante. Crea las issues etc. lo que comentas lo podemos verificar en arquitectura"
- S3 — "A eso EF No nada relacionado con entity framework, lo odio"

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Forward data and culture with independent child condition cache | S1,S3 | internal implementation | Prior build/test green; fresh CI pending | `de5b6028cd328dcaa219ccc7ea99634e6b1c440f` |
| T2: Cover nested objects, collections, missing context, cancellation, and independent executions | S1 | public tests, packaged consumer | Prior tests green; packed consumer canceled before build; fresh CI pending | `de5b6028cd328dcaa219ccc7ea99634e6b1c440f` |
| T3: Release CI and applicable Arquitectura scenario | S2 | CI and consumer | Pending | — |

## Log

- L1: "Evolución de todo el ecosistema. Analiza cómo podemos seguir evolucionando"
- L2: Issue #293. Parent rule sets continue selecting parent chains only; reached children run their default chains, as before. Context crosses fluent ChildRules, collection ChildRules and fluent SetValidator instance/factory. Existing generated and arbitrary interface validators have no context-aware contract and remain unchanged. No new public API or dependency. Child condition caches must be independent per child instance/element; forwarding a cache would incorrectly reuse condition results across elements. Cancellation remains control flow.

- L3: Implemented context/culture forwarding via child-local validation, preserving default child rule-set selection and independent condition caches. Added tests for inline object and collection paths, named selection, concrete validator factory/instance, concurrent async execution, missing/mismatched context and cancellation. Added isolated packed consumer and updated documentation. No API additions. CI and Arquitectura remain pending.

- L4: Exact previous head `de5b6028cd328dcaa219ccc7ea99634e6b1c440f` partial evidence: [CI 52164641257](https://github.com/sergteje/ResulTus/actions/runs/52164641257) build-and-test job 161305342356 passed Contracts tests 135/135 on each net8.0, net9.0, net10.0 and net11.0, zero failed/skipped. Docs and Windows/Linux AOT smoke passed; dependency review 52164641143, CodeQL and GitGuardian also passed. Packed-consumers job 161305342694 was canceled during runner prerequisite `sudo apt-get update && sudo apt-get install -y clang zlib1g-dev` (started 20:09:29 UTC 27 Dec, canceled 02:09:20 UTC 28 Dec), before candidate build/restore; compiler-consumers skipped downstream. No test or product defect observed, but this is not complete CI. Forward merge exact accepted main `ac505d947a2556dab8a20f557b3022cf8dbf78c5`, preserving the existing implementation/tests/docs and all current unrelated changes. Fresh full Release CI with packed and compiler consumer jobs required; do not lower or bypass gates. Coordinated NuGet version/release and actual applicable Arquitectura validation scenario remain pending separately; no local SDK or runtime consumer verification claimed.
