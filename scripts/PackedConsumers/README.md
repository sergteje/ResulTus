# Packed NuGet consumer gate

Run in a checkout with the SDK/runtime lines 8–11 and Native AOT prerequisites installed.
The GitHub Actions `packed-consumers` job runs the same commands:

    dotnet build ResulTus.slnx -c Release
    dotnet build scripts/PackedConsumers/PackedConsumers.csproj -c Release -o /tmp/packed-consumer-tool
    dotnet /tmp/packed-consumer-tool/PackedConsumers.dll self-test
    dotnet /tmp/packed-consumer-tool/PackedConsumers.dll pack --feed /tmp/resultus-feed
    dotnet /tmp/packed-consumer-tool/PackedConsumers.dll run --feed /tmp/resultus-feed --work /tmp/resultus-consumers --diagnostics /tmp/resultus-consumer-logs
    dotnet /tmp/packed-consumer-tool/PackedConsumers.dll compiler-check --feed /tmp/resultus-feed --work /tmp/resultus-compiler-sdk11-net8 --sdk 11.0 --tfm net8.0

Use fresh directories outside the source tree. Runtime consumers are built and executed on
net8.0, net9.0, net10.0 and net11.0 using the repository's SDK 11. The compiler SDK compatibility
matrix uses the same feed and prebuilt tool: SDK 11 on net8–11 must select all six compiler
packages (seven DLLs, including the separate IDE code-fix asset), run the five generated APIs and report RESULT001 and RESULT010; stock SDKs 8–10 must show that their
compilers do not select the versioned assets and fail for the specifically missing generated code.
The analyzer package must contain exactly the analyzer and IDE DLLs, no runtime assets or dependencies; the compiler fixture verifies no Workspace or MEF dependencies leak into its graph and no analyzer load warnings.
See [compiler compatibility](../../docs/compiler-compatibility.md). The runtime fixture calls APIs in every runtime/integration
package and the five generated APIs; the analyzer fixture fails deliberately and must report
RESULT001. The existing metadata-based AOT sample executes as a packed NuGet consumer, both
trimmed and Native AOT (Linux x64).

All orchestration is a dependency-free C# console tool targeting net8.0. The CI job uploads its
framework-dependent binaries separately from the verified feed so the compiler compatibility
matrix can execute the same tool on older SDKs without compiling it with an unsupported compiler.

The generated project has only PackageReference items pinned to exact source-package versions
and no project references. NuGet source mapping allows ResulTus and ResulTus.* solely from
the local candidate feed; third-party dependencies may resolve from NuGet.org. Each restore
uses an isolated global-packages directory; the checker compares every resolved ResulTus package's
ID, version and actual cached .nupkg SHA512 against that feed. This catches accidental public
fallback, even for an already released version. The pack step checks ordinary production project
dependencies in each target framework's nuspec group and rejects leaked private dependencies,
so direct references in the consumer cannot conceal missing manifest edges. External dependency
pruning remains NuGet's per-framework decision. Restoring exact direct candidate versions with warnings as errors also verifies that
all declared dependency ranges accept those candidate versions. The manifest guard has a negative self-test.
All commands fail on errors; logs are retained in the diagnostics directory and printed in Actions.

The combined integration case can still satisfy an edge with a direct dependency. Therefore the
gate also runs one declared case per packable ID (25 today) on net8.0 with SDK 11: the oldest
supported runtime exercises the framework-specific dependency groups without latest-framework
pruning. Each case has a new project/cache and only its primary package, plus explicit consumer-owned
prerequisites. All cases and prerequisites are declared in `IsolatedCase.cs`: the ASP.NET framework
for AspNetCore; the DI implementation for Mediator, Contracts.Mediator and Resilience DI; the
documented compiler/runtime companions for error factories, generated mediator, mapper, union and
contracts. The analyzer case must produce RESULT001 on a deliberately ignored result. All other
cases build and execute a representative API. Contracts' nested contextual validation, Contracts.Mediator's direct typed pipeline/composite
validation, and the FluentValidation adapter's native selection and ordered async validation
share their probe sources with the mixed candidate/public release preflight and public-only
verifier. The isolated Contracts.Mediator generated-pipeline test remains additional coverage.
The existing all-TFM combined and stock compiler matrix, trimmed and Native AOT cases remain unchanged. Output records each package, TFM, companion,
fixture and elapsed added gate time. The `isolated` command reruns that matrix separately on a fresh
work path, optionally with `--tfm net8.0`.

Separately from candidate restore, the manifest guard compares dependency floors with the referenced
project's source Version and external PackageVersion from Directory.Packages.props. Current SDK pack
policy is inclusive minimum without an upper bound; a future intentional different range requires an
explicitly reviewed source policy. This rejects a falsely lowered minimum even when the candidate
restores successfully. At pack/run time the restored source project assets supply the SDK's evaluated
pruning ceilings for each group; unpruned external edges must exist and any pruned exemption applies
only up to the evaluated inclusive ceiling. The isolated project is then restored using that exact
candidate feed, verifies the cached NuGet source metadata and exact bytes, and checks ResulTus dependency
edges in the resolved target graphs. Self-test fixtures reject missing edges, falsely low internal
and external ranges, exact-only ranges, private leak, missing framework reference/graph edge, wrong cache bytes/version and public fallback;
a legitimately SDK-pruned external edge is a positive control.


The release workflow receives the immutable feed artifact ID from the same complete reusable CI
run at the tagged commit, downloads it with digest validation, selects the package/symbol bytes
by exact version and retains their digests for publishing. It does not rebuild or repack after
the consumer gate. No production publication occurs on pull requests or main pushes.

When adding a package, add its representative assertion and update the package coverage set in
`ConsumerMatrix.cs` (which fails if the source package set changes).
