# Retain a fixed manual Mutato Union value lane

Objective: add the separately verified Union value pilot while sharing the existing Collections proof implementation.
Branch: `quality/mutato-union-pilot`. Delivery: separate PR for #410, roadmap #409; no publication.
Test runner: exact isolated Mutato 0.9.15 proofs, static parity and normal CI.

## Specs

- **S1** — "Adoptemos mutato"

The reviewed decision is a staged, opt-in migration, not an unrestricted tool
replacement or ordinary CI gate. Only previously admitted benign scopes are
included.

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | common fixed proof helper | candidate prepared | this commit |
| T2 | S1 | manual Union lane | candidate prepared | this commit |
| T3 | S1 | preservation of Collections lane | static parity prepared; exact proof pending | this commit |
| T4 | S1 | documentation and CI | exact regression proofs and ordinary CI pending | this commit |

## Log

### L1 — owner request (verbatim)

> Adoptemos mutato

### L2 — exact prior Union proof

Run 52848847167 at reviewed main 29eb2b7f generated 14 mutants only in
Union.cs, with four directly killed, ten no coverage and no other statuses.
The single existing property fact passed both native and Mutato baselines.
The complete actual catalog matched the report and both direct activation
witnesses were verified. The 28.57% score is limited to this one file/test;
it is not Union package coverage.

### L3 — durable integration

Use two fixed literal entrypoints and a shared proof implementation with
immutable reviewed manifests. Keep the existing Collections YAML exactly
unchanged. The Union workflow is manual default-main only, with no arbitrary
scope, selector or ref inputs. Existing source, tests, normal CI, release
and Stryker history are unchanged. Both exact prior bounded scopes must be
regression-verified independently before accepting the extraction; do not
automatically broaden the campaign.
