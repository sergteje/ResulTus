# Cover nominal Option value operations and adopt its fixed manual lane

Objective: address the measured Option no-coverage paths using native assertions,
then admit the same exact one-file lane manually while preserving Union, Either
and Collections. Delivery: separate PR for #416, Refs #409; no production edits
or publication.

## Specs

- **S1** — "Adoptemos mutato"

Two native Facts for nominal in-memory Option behavior. No effectful callbacks,
exception paths, new dependencies, product changes or arbitrary selectors.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | two nominal native Option facts | candidate prepared | edcf85a30b3da8c32858f5c285ea98cf1f3cfe9b |
| T2 | S1 | fixed manual lane, shared subtree pins and explicit exclusions | candidate prepared | this commit |
| T3 | S1 | exact separate Option proof and Union/Either regressions, ordinary CI | pending independent review | this commit |

## Log

### L1 — owner request (verbatim)

> Adoptemos mutato

### L2 — observed gap

Exact one-file, one-existing-Fact pilot run 52862405243 measured 19 mutants:
5 directly killed, 14 no coverage. No survivors or other statuses. Restricted
26.32% is not a package-wide result. The gap is in nominal flags/access,
fallbacks, Bind, Filter and alternatives. No mutations emitted for Zip;
do not infer mutation coverage of that operation. Preserve the historical
artifact and catalog.

### L3 — bounded candidate

Append the two native integer-only Facts to the shared PropertyTests.cs;
all six prior Facts and the old FluentAssertions test files remain unchanged.
The new exact source commit anchors the reviewed subtree for three fixed lanes.
The previous three selected Union and Either Facts each remain selected and
the two new Option Facts are explicitly excluded from both. The new fixed Option
entrypoint selects only its existing property and two nominal Facts, with every
other source file excluded. Existing Collections/Union/Either workflows remain
byte-identical. The new workflow accepts no input and can run only on trusted
default main, retaining the validated graph, isolation, attribution and evidence
checks. Fresh Option proof and independent Union/Either regressions required.
No score promise.
