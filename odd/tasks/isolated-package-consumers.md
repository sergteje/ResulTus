# Isolated package consumers — RT-027

**Objective.** Resolve #120 with an isolated case for each candidate package and independent
validation of dependency ranges.
**Branch.** ci/isolated-package-consumers.
**Delivery strategy.** One PR, reuse the existing immutable feed and prebuilt C# tool.
**Test runner.** PackedConsumers self-test and CI packed consumer matrix.

## Specs

**S1** — Owner request: "Sigue con el resto de issues y pr que están en el chat de ResulTus".
For #120, inventory every package, restore in an isolated cache with only its documented consumer
prerequisites, and prove representative APIs/compiler behavior.
**S2** — Same request, #120: independently verify declared dependency floors and target groups,
SDK pruning, actual candidate source and bytes, and restored graph; retain diagnostics and timing
before publication, without repacking.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1 | inline | implemented, awaiting CI | this commit |
| T2 | S2 | inline | implemented, awaiting CI | this commit |

## Log

**L1 — Owner request (verbatim).** "Sigue con el resto de issues y pr que están en el chat de ResulTus"

**L2 — Decision.** Keep the existing combined all-TFM integration and SDK/AOT gates. Add one
independent net8.0 case per candidate ID using SDK11. Explicit compiler/runtime companions only,
plus the ASP.NET framework and the DI container where the consumer needs them. Use source project
versions and central external versions as the compatibility floor policy for all target groups,
and independently evaluated restore pruning ceilings for external edge exemptions. The source and
byte checks run on real cached candidate packages. The release still publishes the prevalidated
immutable feed, not a second pack.

**L3 — Evidence.** Local SDK 11.0.100 Release build of the C# tool: zero warnings/errors;
`PackedConsumers.dll self-test` PASS. Full candidate feed and consumer CI pending.

**L4 — Evidence.** CI 51752975371 verified real manifest floors, combined net8–11,
negative analyzer, trimmed and Native AOT candidate cases. It caught the nullable sequence
fixture; add an explicit null guard. With the verified 25-package feed from CI 51752139824
(artifact SHA256 checked), local isolated SDK11/net8.0.34 execution then passed 24/25 cases
in 179.3 seconds. The only remaining compile failure was the dual-interface fluent contract
validator registration overload: explicitly select the synchronous validator interface;
focused corrected build and execution passed with zero warnings/errors. The matrix now attempts
all 25 cases and reports failures collectively. Add missing framework-reference and resolved-graph
edge fixtures; final tool self-test passed locally. No threshold, shipping version, tag or public
publication changed.
