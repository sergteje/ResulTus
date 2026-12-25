# Distinguish overloaded public signatures

- Objective — resolve #112
- Branch — fix/api-snapshot-identity-112
- Delivery — one pull request for this issue
- Runner — xUnit v3, Release, net8.0 through net11.0

## Specs

S1 — “Dale comienza con esas 2” — Distinguish overloaded public signatures (#112).

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| T1 | S1 | Shared renderer and comparator | Implemented | f02dd87 |
| T2 | S1 | Regression coverage and documentation | Implemented | This commit |

## Log

L1 — Dale comienza con esas 2

L2 — [Generation run](https://github.com/sergteje/ResulTus/actions/runs/51737692646/job/159941079914) produced identical hashes on two writes and passed --check for all 19 contracts. Seventeen files changed. Removing the newly rendered metadata recovers every old signature in order. The temporary generation job is removed.
