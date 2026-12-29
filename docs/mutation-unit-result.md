# Unit Result mutation pilot

This second scoped pilot measures the unit `Result.cs` against the existing `ResultTests.cs`, `ExceptionCaptureTests.cs` and `MatchContractTests.cs`. It is not a full Core baseline. It uses Stryker 5.2.0, net10.0 Release and a disposable xUnit 2.9.3 VSTest clone; the normal xUnit v3 suite is unchanged. See [the Error.cs pilot](mutation-testing.md) for the diagnostic runner history.

Run from a clean checkout with SDK 11 and .NET 10 runtime:

```bash
bash scripts/run-mutation-result-pilot.sh
```

The manual/path-triggered workflow retains raw JSON/HTML, logs, clone-only patch, provenance and separate status counts. The initial run used only `ResultTests.cs`; its survivor counts are not directly comparable with the expanded test selection. The additional existing tests exercise synchronous `Try`/exception handling and null callback contracts; a direct Core outcome-contract test checks the result type in both states. Async test files use xUnit v3 `TestContext` and are not included under the isolated v2 runner; review remaining survivors accordingly. No numeric mutation gate is imposed; lack of any killed mutant fails the evidence check. Review survivors and timeouts before making any claim; a score does not describe code outside this file or tests outside this slice.
