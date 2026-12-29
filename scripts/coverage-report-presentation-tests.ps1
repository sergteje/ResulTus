# Exercise the real gate and ReportGenerator presentation with deterministic Cobertura
# inputs. The dotnet test command alone is replaced with an invocation-specific fake.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage-report.ps1')
. (Join-Path $PSScriptRoot 'coverage-report-export.ps1')
function Assert-Equal($actual, $expected) {
    if ($actual -ne $expected) { throw "Expected $expected, got $actual" }
}
function Expect-Failure([scriptblock]$Action, [string]$Message) {
    try { & $Action | Out-Null } catch {
        if ($_.Exception.Message.Contains($Message)) { return }
        throw
    }
    throw "Expected failure containing '$Message'"
}

$root = Split-Path $PSScriptRoot -Parent
$temp = Join-Path ([IO.Path]::GetTempPath()) "coverage-presentation-fixture-$([Guid]::NewGuid().ToString('N'))"
[void](New-Item -ItemType Directory -Path $temp)
$originalRunnerTemp = $env:RUNNER_TEMP
$originalSummary = $env:GITHUB_STEP_SUMMARY
try {
    $env:RUNNER_TEMP = $temp
    $env:GITHUB_STEP_SUMMARY = Join-Path $temp 'ci-summary.md'
    $raw = Join-Path $temp 'input.xml'
    $sample = @'
<coverage><packages>
  <package name="ResulTus">
    <classes>
      <class filename="ResulTus/Error.cs"><lines><line number="15" hits="0"/><line number="16" hits="1"/></lines></class>
      <class filename="ResulTus/./Error.cs"><lines><line number="15" hits="2"/></lines></class>
      <class filename="/private/sensitive/Hidden.cs"><lines><line number="42" hits="0"/></lines></class>
    </classes>
  </package>
  <package name="Other.Fixture"><classes><class filename="Fake.cs"><lines><line number="10" hits="1"/></lines></class></classes></package>
</packages></coverage>
'@
    [IO.File]::WriteAllText($raw, $sample)
    $export = Join-Path $temp 'export'
    Initialize-CoveragePresentation $export
    Expect-Failure { Initialize-CoveragePresentation $export } 'already exists'
    $tracked = Get-CoverageSourcePaths $root
    $counts = Get-ModuleCoverage 'ResulTus' $raw -IncludeLocations
    Assert-Equal $counts.Covered 2
    Assert-Equal $counts.Valid 3
    Export-ModuleCoveragePresentation 'ResulTus' $counts (Join-Path $export 'inputs') $root $tracked
    $clean = [IO.File]::ReadAllText((Join-Path $export 'inputs/ResulTus.xml'))
    if ($clean.Contains('Other.Fixture') -or $clean.Contains('/private/sensitive')) { throw 'Unrelated package or raw path leaked' }
    if (-not $clean.Contains('src/ResulTus/Error.cs') -or -not $clean.Contains('unmapped/ResulTus/')) { throw 'Unexpected source mapping' }
    $exported = Get-ModuleCoverage 'ResulTus' (Join-Path $export 'inputs/ResulTus.xml')
    Assert-Equal $exported.Valid 3
    Assert-Equal $exported.Covered 2

    # Run the real gate against deterministic reports through its unchanged collection path.
    # All modules receive one covered location except Core, which has 2/3 unique lines.
    # Transitive package nodes are deliberate: each module must use only its own locations.
    $allPackages = @(Get-ChildItem (Join-Path $root 'src') -Directory | ForEach-Object {
        if ($_.Name -eq 'ResulTus') { return }
        "<package name='$($_.Name)'><classes><class filename='unlisted.cs'><lines><line number='1' hits='1'/></lines></class></classes></package>"
    }) -join ''
    $fixtureXml = $sample.Replace('</packages>', "$allPackages</packages>")
    function dotnet {
        $directory = $args[[Array]::IndexOf($args, '--results-directory') + 1]
        [IO.File]::WriteAllText((Join-Path $directory 'coverage.cobertura.xml'), $fixtureXml)
        $global:LASTEXITCODE = 0
    }
    try {
        $output = Join-Path $temp 'gate'
        & (Join-Path $PSScriptRoot 'coverage-gate.ps1') -Root $root -Threshold 0.90 -ReportOutput $output 6>&1 |
            ForEach-Object { Write-Host ("$_" -replace '^::error::', '[expected fixture diagnostic] ') }
        Assert-Equal $LASTEXITCODE 1
    } finally { Remove-Item Function:dotnet }
    $summaryPath = Join-Path $output 'gate-summary.json'
    $manifest = Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
    $core = @($manifest.packages | Where-Object { $_.package -eq 'ResulTus' })[0]
    Assert-Equal $core.covered 2
    Assert-Equal $core.valid 3
    Assert-Equal $core.status 'BelowThreshold'
    Assert-Equal $core.presentationStatus 'Ready'
    Assert-Equal $core.rawSha256.Length 64
    Assert-Equal $core.inputSha256.Length 64
    Assert-Equal @($manifest.packages | Where-Object status -ne 'Pass').Count 1

    # Gate intentionally failed; nevertheless actual pinned ReportGenerator must produce HTML.
    & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $output
    if (-not (Test-Path -LiteralPath (Join-Path $output 'html/index.html'))) { throw 'HTML was not produced after threshold failure' }
    Assert-Equal (Test-Path -LiteralPath (Join-Path $output 'html/Summary.json')) $true
    $rendered = Get-Content -LiteralPath (Join-Path $output 'html/Summary.json') -Raw | ConvertFrom-Json
    Assert-Equal $rendered.summary.coveredlines 20
    Assert-Equal $rendered.summary.coverablelines 21
    foreach ($artifact in Get-ChildItem -LiteralPath $output -Recurse -File | Where-Object Extension -in '.html', '.xml', '.json', '.md') {
        $body = Get-Content -LiteralPath $artifact.FullName -Raw
        if ($body.Contains('/private/sensitive') -or $body.Contains($root)) { throw "Private path leaked to $($artifact.Name)" }
    }
    $overview = Get-Content -LiteralPath (Join-Path $output 'gate-summary.md') -Raw
    if (-not $overview.Contains('BelowThreshold') -or -not $overview.Contains('66.67%')) { throw 'Gate evidence missing from summary' }
    # Invalid/stale manifests and missing inputs cannot become a successful 100% report.
    $missing = Join-Path $temp 'missing'
    Initialize-CoveragePresentation $missing
    Expect-Failure { & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $missing } 'Missing coverage gate summary'
    $stale = Join-Path $temp 'stale'
    Initialize-CoveragePresentation $stale
    $manifest.commit = '0000000000000000000000000000000000000000'
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $stale 'gate-summary.json')
    Expect-Failure { & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $stale } 'Stale or incompatible'
    $manifest = Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
    $broken = Join-Path $temp 'broken'
    Initialize-CoveragePresentation $broken
    Copy-Item -LiteralPath (Join-Path $output $core.input) -Destination (Join-Path $broken $core.input)
    Add-Content -LiteralPath (Join-Path $broken $core.input) -Value '<invalid'
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $broken 'gate-summary.json')
    Expect-Failure { & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $broken } 'No valid presentation inputs'
    $partial = Join-Path $temp 'partial'
    Initialize-CoveragePresentation $partial
    Copy-Item -Path (Join-Path $output 'inputs/*.xml') -Destination (Join-Path $partial 'inputs')
    Remove-Item -LiteralPath (Join-Path $partial $core.input)
    $core.status = 'Error'
    $core.presentationStatus = 'NotAvailable'
    $manifest.packages[0] = $core
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $partial 'gate-summary.json')
    Expect-Failure { & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $partial } 'Incomplete coverage presentation'
    Assert-Equal (Test-Path -LiteralPath (Join-Path $partial 'html/index.html')) $true
    $manifest.packages = @($core)
    $inventory = Join-Path $temp 'inventory'
    Initialize-CoveragePresentation $inventory
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $inventory 'gate-summary.json')
    Expect-Failure { & (Join-Path $PSScriptRoot 'coverage-report-html.ps1') -Root $root -ReportOutput $inventory } 'Incomplete package inventory'
    Write-Host '[coverage presentation fixtures] PASS'
} finally {
    $env:RUNNER_TEMP = $originalRunnerTemp
    $env:GITHUB_STEP_SUMMARY = $originalSummary
    Remove-Item -LiteralPath $temp -Recurse -Force
}
