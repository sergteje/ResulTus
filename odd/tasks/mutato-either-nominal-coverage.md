# Cover nominal Either value operations and adopt its fixed manual lane

Objective: address the measured Either no-coverage paths using native assertions,
then admit the same exact one-file lane manually while preserving Union and Collections.
Delivery: separate PR for #414, Refs #409; no production edits or publication.

## Specs

- **S1** — "Adoptemos mutato"

Two native Facts for nominal in-memory Either behavior. No effectful callbacks,
exception paths, new dependencies, product changes or arbitrary selectors.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | two nominal native Either facts | candidate prepared | e45f33ec0cfef1f6c9afcc59e17db171fee6ea58 |
| T2 | S1 | fixed manual lane, shared subtree pins and explicit exclusions | candidate prepared | this commit |
| T3 | S1 | exact separate Either proof and Union regression, ordinary CI | pending independent review | this commit |

## Log

### L1 — owner request (verbatim)

> Adoptemos mutato

### L2 — observed gap

Exact one-file, one-existing-Fact pilot run 52856298596 measured 16 mutants:
4 directly killed, 12 no coverage. No survivors or other statuses. Restricted
25% is not a package-wide result. The gap is in nominal access, match and
Map/MapLeft/Bind execution. Preserve the historical artifact and catalog.

### L3 — bounded candidate

Append the two native integer-only Facts to the shared PropertyTests.cs;
all four prior Facts and the old FluentAssertions test files remain unchanged.
The new exact source commit anchors the reviewed subtree for both fixed lanes.
The previous three Union Facts remain selected and the two new Either Facts
are explicitly excluded from Union. The new fixed Either entrypoint selects
only the shared existing property and its two nominal Facts, with every other
source file excluded. Existing Collections/Union workflows remain byte-identical.
The new workflow accepts no input and can run only on trusted default main;
it retains the validated graph, isolation, attribution and evidence checks.
Fresh exact proof and Union regression are required. No score promise.
