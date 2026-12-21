# ResulTus.Contracts.SourceGenerators changelog

All notable changes to `ResulTus.Contracts.SourceGenerators` are documented in this file.

## [Unreleased]

## [0.1.0] - 2026-12-21

### Added

- Incremental `ContractGenerator` that emits one reflection-free `<Type>Validator` per `[Contract]`
  type, including built-in rules, comparisons, custom rules and nested contract composition.
- Compile-time diagnostics `RESULTCONTRACT001`-`RESULTCONTRACT007` for invalid shapes and rules.
