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
packages, run the five generated APIs and report RESULT001; stock SDKs 8–10 must show that their
compilers do not select the versioned assets and fail for the specifically missing generated code.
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

The release workflow receives the immutable feed artifact ID from the same complete reusable CI
run at the tagged commit, downloads it with digest validation, selects the package/symbol bytes
by exact version and retains their digests for publishing. It does not rebuild or repack after
the consumer gate. No production publication occurs on pull requests or main pushes.

When adding a package, add its representative assertion and update the package coverage set in
`ConsumerMatrix.cs` (which fails if the source package set changes).
