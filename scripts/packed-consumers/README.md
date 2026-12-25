# Packed NuGet consumer gate

Run in a checkout with the SDK/runtime lines 8–11 and Native AOT prerequisites installed.
The GitHub Actions `packed-consumers` job runs the same commands:

    dotnet build ResulTus.slnx -c Release
    python3 scripts/packed-consumers/pack.py --feed /tmp/resultus-feed
    python3 scripts/packed-consumers/run.py --feed /tmp/resultus-feed --work /tmp/resultus-consumers --diagnostics /tmp/resultus-consumer-logs

Use fresh directories outside the source tree. Runtime consumers are built and executed on
net8.0, net9.0, net10.0 and net11.0 using the repository's SDK 11. The compiler SDK compatibility
matrix is a separate concern (#91). The runtime fixture calls APIs in every runtime/integration
package and the five generated APIs; the analyzer fixture fails deliberately and must report
RESULT001. The existing metadata-based AOT sample executes as a packed NuGet consumer, both
trimmed and Native AOT (Linux x64).

The generated project has only PackageReference items pinned to exact source-package versions
and no project references. NuGet source mapping allows ResulTus and ResulTus.* solely from
the local candidate feed; third-party dependencies may resolve from NuGet.org. Each restore
uses an isolated global-packages directory; the checker compares every resolved ResulTus package's
ID, version and actual cached .nupkg SHA512 against that feed. This catches accidental public
fallback, even for an already released version. The pack step checks ordinary production project
and package dependencies in each target framework's nuspec group and rejects leaked private
dependencies, so a consumer's direct references cannot conceal missing manifest edges. The
manifest guard has a negative unit test. All commands fail on errors; logs are retained
in the diagnostics directory and printed in Actions.

The release workflow receives the immutable feed artifact ID from the same complete reusable CI
run at the tagged commit, downloads it with digest validation, selects the package/symbol bytes
by exact version and retains their digests for publishing. It does not rebuild or repack after
the consumer gate. No production publication occurs on pull requests or main pushes.

When adding a package, add its representative assertion and update the package coverage set in
`run.py` (which fails if the source package set changes).
