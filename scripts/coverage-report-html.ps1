# Render the gate's explicit, invocation-local inputs. This is not a second coverage gate.
param(
    [Parameter(Mandatory)][string]$ReportOutput,
    [string]$Root = (Split-Path $PSScriptRoot -Parent)
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage-report.ps1')

$ReportOutput = [IO.Path]::GetFullPath($ReportOutput)
$Root = [IO.Path]::GetFullPath($Root)
$summaryPath = Join-Path $ReportOutput 'gate-summary.json'
if (-not (Test-Path -LiteralPath $summaryPath -PathType Leaf)) { throw 'Missing coverage gate summary; no current report was produced' }
$manifest = Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
$commit = git -C $Root rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $manifest.schemaVersion -ne 1 -or $manifest.commit -cne $commit -or
    $manifest.framework -cne 'net10.0' -or $manifest.configuration -cne 'Release' -or
    $manifest.runId -cne $env:GITHUB_RUN_ID -or $manifest.runAttempt -cne $env:GITHUB_RUN_ATTEMPT) {
    throw 'Stale or incompatible coverage gate summary (commit, run, configuration or framework)'
}
if ($null -eq $manifest.threshold -or $manifest.threshold -lt 0 -or $manifest.threshold -gt 1) {
    throw 'Invalid coverage gate summary threshold'
}
$htmlDirectory = Join-Path $ReportOutput 'html'
if (Test-Path -LiteralPath $htmlDirectory) { throw 'Existing HTML directory; do not reuse coverage invocation output' }

$summary = [System.Collections.Generic.List[string]]::new()
$summary.Add('### Coverage — authoritative gate results')
$summary.Add('')
$summary.Add("Commit: $($manifest.commit) · Release / net10.0 · threshold $($manifest.threshold * 100)%")
$summary.Add('')
$summary.Add('| Package | Covered / valid | Line coverage | Gate | HTML input |')
$summary.Add('| --- | ---: | ---: | --- | --- |')
$inputs = [System.Collections.Generic.List[string]]::new()
$expectedProjects = @{}
foreach ($entry in Get-CoverageGateProjects) { $expectedProjects[$entry.pkg] = $entry.tests }
if (@($manifest.packages).Count -ne $expectedProjects.Count) { throw 'Incomplete package inventory in gate summary' }
$renderedCovered = 0
$renderedValid = 0
$errors = 0
$seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($row in $manifest.packages) {
    $package = [string]$row.package
    if (-not $expectedProjects.ContainsKey($package) -or $row.testProject -cne $expectedProjects[$package] -or -not $seen.Add($package)) {
        throw 'Invalid or duplicate package identity in gate summary'
    }
    $countsText = '—'
    $rateText = '—'
    $gateText = 'Error'
    $presentationText = 'Unavailable'
    try {
        if ($row.status -notin @('Pass', 'BelowThreshold')) { throw 'No validated own-module coverage' }
        if ($null -eq $row.covered -or $null -eq $row.valid -or $row.valid -le 0 -or
            $row.covered -lt 0 -or $row.covered -gt $row.valid) { throw 'Invalid gate counts' }
        $countsText = "$($row.covered) / $($row.valid)"
        $rate = $row.covered / $row.valid
        $rateText = ($rate * 100).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + '%'
        $expectedStatus = if ($rate -ge $manifest.threshold) { 'Pass' } else { 'BelowThreshold' }
        if ($row.status -cne $expectedStatus) { throw 'Gate status contradicts unrounded line counts' }
        $gateText = $row.status
        if ($row.presentationStatus -cne 'Ready' -or $row.input -cne "inputs/$package.xml" -or
            $row.rawSha256 -notmatch '^[0-9A-Fa-f]{64}$' -or $row.inputSha256 -notmatch '^[0-9A-Fa-f]{64}$') {
            throw 'Missing or invalid presentation input provenance'
        }
        $path = Join-Path $ReportOutput $row.input
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $row.inputSha256) {
            throw 'Missing or altered presentation input'
        }
        $counts = Get-ModuleCoverage -Module $package -Report $path
        if ($counts.Covered -ne $row.covered -or $counts.Valid -ne $row.valid) {
            throw 'Presentation input does not match gate counts'
        }
        $inputs.Add($path)
        $renderedCovered += $counts.Covered
        $renderedValid += $counts.Valid
        $presentationText = 'Ready'
    } catch {
        # The gate already printed the original diagnostic. Do not copy raw XML attributes,
        # arbitrary exception text or absolute runner paths into the downloadable overview.
        $errors++
        Write-Host "::warning::$package coverage presentation unavailable (see gate and renderer logs): $($_.Exception.Message)"
    }
    $summary.Add("| $package | $countsText | $rateText | $gateText | $presentationText |")
}
$summary.Add('')
$summary.Add('HTML is a unique-line projection of the validated gate inputs. Source-unmapped locations retain their counts without source text. No branch coverage or complexity claim is made.')
$summary.Add('The JSON manifest is authoritative for gate counts; a combined HTML overview is presentation only.')
if ($errors -gt 0) { $summary.Add("Incomplete report: $errors package input(s) unavailable. See workflow logs.") }
$summary | Set-Content -LiteralPath (Join-Path $ReportOutput 'gate-summary.md') -Encoding utf8
if ($env:GITHUB_STEP_SUMMARY) { $summary | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8 }

if ($inputs.Count -eq 0) { throw 'No valid presentation inputs; coverage is unavailable, not 100%' }

# Generate from explicit digest-verified sanitized module inputs, never a wildcard.
# Source lookup is limited to repository-relative file paths emitted by the exporter.
Push-Location $Root
try {
    dotnet tool run reportgenerator -- "-reports:$($inputs -join ';')" "-targetdir:$htmlDirectory" '-reporttypes:Html;JsonSummary' '-sourcedirs:.' "-title:ResulTus gate line coverage"
    if ($LASTEXITCODE -ne 0) { throw "ReportGenerator failed (exit $LASTEXITCODE)" }
} finally { Pop-Location }
if (-not (Test-Path -LiteralPath (Join-Path $htmlDirectory 'index.html') -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $htmlDirectory 'Summary.json') -PathType Leaf)) {
    throw 'ReportGenerator did not create its expected HTML and JSON outputs'
}
$rendered = Get-Content -LiteralPath (Join-Path $htmlDirectory 'Summary.json') -Raw | ConvertFrom-Json
if ($rendered.summary.coveredlines -ne $renderedCovered -or $rendered.summary.coverablelines -ne $renderedValid) {
    throw 'ReportGenerator line counts do not match the validated presentation inputs'
}
if ($errors -gt 0) { throw "Incomplete coverage presentation ($errors package input(s) unavailable); valid inputs rendered" }
