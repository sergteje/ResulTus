# Coverage reports for contributors

The Release CI job still enforces **at least 90% unique line coverage for each gated
package**. An ecosystem-wide average is not an alternative to this gate. The dedicated
Coverlet test invocation for each package uses `net10.0`; its own-module locations are
counted once and a location is covered if any copy has a positive hit. Transitive package
nodes, duplicate method summaries and other frameworks do not inflate the result.
Analyzers and source generators continue to use their separate contract-driven suites.

## View a CI report

In the CI run's artifacts, download `coverage-reports-<run-id>-<attempt>` and extract the
whole directory. Reports are retained for seven days, including when a package fails the
threshold. Open `html/index.html` to browse the modules, files and covered/uncovered
lines. The artifact includes:

- `gate-summary.md`: per-package numerator, denominator, percentage and gate status;
  the same table is published to the GitHub job summary.
- `gate-summary.json`: machine-readable authoritative gate results, including the
  configuration, framework, threshold, commit, run/attempt, test project and the SHA-256
  fingerprints of the original report and the derived input for every valid package.
- `inputs/*.xml`: per-module sanitized Cobertura projections of the exact validated line
  locations, used by ReportGenerator.
- `html/`: navigable ReportGenerator HTML and `Summary.json` (a presentation aggregate,
  not the gate decision).

A failed test invocation, missing/multiple or malformed reports, or a stale/incomplete
presentation manifest cannot produce a successful report. The gate and renderer print
explicit diagnostics, and when possible the artifact retains the table and partial HTML
for valid packages. The raw invocation-local reports are retained on runner disk when
coverage fails; they are not uploaded because collector metadata can contain absolute
paths. The sanitized artifact retains the validated lines, gate counts, failure status
and input fingerprints instead. Inspect workflow logs for the original failure details.
Only tracked repository-relative source paths are displayed. Unknown or aliasing source
locations retain distinct coverage counts under opaque identifiers, without source text.
Branch, method, or complexity coverage is not measured by this presentation.

## Reproduce locally

From the repository root with the pinned SDK and PowerShell installed:

```powershell
dotnet tool restore
dotnet build ResulTus.slnx -c Release
$report = Join-Path ([IO.Path]::GetTempPath()) "resultus-html-$([Guid]::NewGuid())"
pwsh -File scripts/coverage-gate.ps1 -Threshold 0.90 -ReportOutput $report
pwsh -File scripts/coverage-report-html.ps1 -ReportOutput $report
```

Run the renderer even if the gate returns a failing exit code; a below-threshold package
can still have valid diagnostic data. Use a fresh directory for every invocation and the
same source checkout (commit) when rendering. Neither tool is a dependency of any
published ResulTus package. ReportGenerator is restored from the repository-local tool
manifest; no globally installed tool is required.

The calculator and the actual pinned ReportGenerator are exercised by
`scripts/coverage-report-tests.ps1` and `scripts/coverage-report-presentation-tests.ps1`,
respectively. The latter uses deterministic Cobertura inputs without a second build.
