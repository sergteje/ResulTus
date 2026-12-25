# fix(api): validate inventory and distinguish member shapes

Objective — Discover tests from shipped assemblies and verify the full file inventory. Render static members, array ranks, event types and indexers. Regenerate public contracts twice and verify stable hashes.

Branch — audit3/api  
Delivery — one PR for the related findings  
Runner — xUnit v3 in Release, net8.0 through net11.0

## Specs

S1 — “Pues crea issues PRs etcétera”

## Tasks

| ID | Spec | Route | Status | Commit |
| --- | --- | --- | --- | --- |
| A12 | S1 | #147 Detect missing API snapshots independently of file discovery | Implemented | This PR |
| A13 | S1 | #148 Distinguish array shapes, static members, events and indexers in API snapshots | Implemented | This PR |

## Log

L1 — Pues crea issues PRs etcétera

L2 — Discover tests from shipped assemblies and verify the full file inventory. Render static members, array ranks, event types and indexers. Regenerate public contracts twice and verify stable hashes.
