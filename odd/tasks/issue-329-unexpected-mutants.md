# Unexpected error mutation regressions (#329)

Objective: cover the two surviving Error.FromException mutants from the bounded Core pilot.
Branch: quality/329-unexpected-regressions. Delivery: regression tests and mutation CI trigger.
Test runner: Release CI and bounded Stryker net10.0 pilot.

## Specs

- S1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- S2 — Check the null-argument contract and the fully-qualified exception-type code using observable public behavior.

## Tasks

| Task | Spec | Route | Status | Commit |
|---|---|---|---|---|
| T1: Inspect surviving mutants | S1,S2 | Actions JSON report | Done | — |
| T2: Add focused regression cases and trigger the mutation pilot on scope changes | S1,S2 | Tests and workflow | Implemented; CI pending | — |
| T3: Verify mutants are killed and full CI passes | S1,S2 | Actions | Pending | — |

## Log

- L1 — "Pues puedes comenzar y lo haría por calidad transversal yo creo. Asigna tantos subagentes como consideres oportuno"
- L2 — Run 52526624834 artifact 18146761850: mutant 10 deletes the null guard and mutant 11 substitutes the short type name for the fully qualified name. These are independently observable differences; do not mark either equivalent.
- L3 — SDK unavailable locally. CI must demonstrate execution and the mutation report must prove which of these mutants are killed.

- L4 — Initial Actions run 52535648502 failed to compile: the new tests called the wrong factory overload. Corrected the calls to FromException before retrying.
