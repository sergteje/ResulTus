# Cover nominal Union value operations with native assertions

Objective: address the observed no-coverage paths of the fixed Union Mutato lane without changing the product.
Branch: `test/mutato-union-nominal-coverage`. Delivery: separate PR for #412, roadmap #409; no publication.
Test runner: ordinary xUnit suite and exact isolated Mutato 0.9.15 lane.

## Specs

- **S1** — "Adoptemos mutato"

The staged decision is to add two native nominal value tests for the existing
whole-file Union scope; no additional source file, exception or effectful
behavior is included.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | two native value facts | candidate prepared | ab36ba923c1db26c4a751b7efece537b6bcfc46a |
| T2 | S1 | atomic fixed manifest and manual selection | candidate prepared | this commit |
| T3 | S1 | exact proof and ordinary CI | pending independent review | this commit |

## Log

### L1 — owner request (verbatim)

> Adoptemos mutato

### L2 — observed gap

Run 52848847167 measured the original one-file/one-property Union lane.
Four mutants were directly killed; ten were not covered rather than survived.
The unvisited operations are IsFirst/IsSecond, TryGetFirst/TryGetSecond,
Match, MapFirst and MapSecond. Keep this historical result, not a package
score.

### L3 — bounded test-only follow-up

Append two native xUnit facts using synthetic integer alternatives and pure
static callbacks to the existing property test file. Preserve older tests,
including their FluentAssertions and exception verification. The exact test
source commit is the provenance anchor for the updated fixed manifest; the
manual workflow checksum and selected identities advance atomically in the
same PR. Existing Collections, source, dependencies, regular CI, Stryker
history and release are unchanged. Require ordinary CI and independently
admitted same-file proof, recording actual outcome with no numeric score gate.
