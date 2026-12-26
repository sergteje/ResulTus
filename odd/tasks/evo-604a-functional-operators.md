# EVO-604a — Functional operators

**Objective.** Complete missing Option, Either and Union operators without changing the existing domain or wire contracts.
**Branch.** `feat/evo-604a-functional-operators-258`
**Delivery.** Additive API surface in Union, independently versioned by the release batch; no dependencies.
**Test runner.** `dotnet test tests/ResulTus.Union.Tests/ResulTus.Union.Tests.csproj -c Release`

## Specs

**S1.** "Add only missing operators after inventory: Option.Zip tuple/selector, lazy alternative/fallback where absent; Either/Union BiMap only active branch selected."

**S2.** "Preserve default/Some(null) semantics and no implicit loss."

**S3.** "Tests, docs, API snapshot and allocation checks where applicable. No typed interop yet."

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2 | inline | done | this commit |
| T2 | S3 | inline | done | this commit |

## Log

**L1 — Issue #258.** "Add only missing operators after inventory: Option.Zip tuple/selector, lazy alternative/fallback where absent; Either/Union BiMap only active branch selected. Preserve default/Some(null) semantics and no implicit loss. Tests, docs, API snapshot and allocation checks where applicable. No typed interop yet."

**L2.** Inventory found Option eager value fallback, Map/Bind/Filter; Either Map/MapLeft/Bind; Union MapFirst/MapSecond. New APIs only cover missing behavior. GetValueOrElse avoids introducing an ambiguous overload of GetValueOr for delegate payloads; callbacks validated unconditionally as in Match, invoked only on active state.
