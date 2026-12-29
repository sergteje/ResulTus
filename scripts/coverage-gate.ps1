# Coverage gate (PowerShell): per-package >=90% lines, measured per module.
# Excluded deliberately: Analyzers and SourceGenerators (contract-driven coverage).
param(
    [string]$Root = (Split-Path $PSScriptRoot -Parent),
    [double]$Threshold = 0.90,
    [switch]$CompareLegacy,
    [string]$ReportOutput
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage-report.ps1')
$presentationRows = [System.Collections.Generic.List[object]]::new()
$presentationErrors = 0
if ($ReportOutput) {
    . (Join-Path $PSScriptRoot 'coverage-report-export.ps1')
    $ReportOutput = [IO.Path]::GetFullPath($ReportOutput)
    Initialize-CoveragePresentation -Output $ReportOutput
    $trackedPaths = Get-CoverageSourcePaths -Root $Root
}
$projects = @(Get-CoverageGateProjects)


$tempRoot = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [IO.Path]::GetTempPath() }
$resultsRoot = Join-Path $tempRoot "resultus-coverage-$([Guid]::NewGuid().ToString('N'))"
[void](New-Item -ItemType Directory -Path $resultsRoot)
$failures = 0
foreach ($entry in $projects) {
    $testProject = Join-Path $Root $entry.tests
    $row = [ordered]@{
        package = $entry.pkg
        testProject = $entry.tests
        covered = $null
        valid = $null
        status = 'Error'
        rawSha256 = $null
        input = $null
        inputSha256 = $null
        presentationStatus = 'NotAvailable'
    }
    try {
        $file = Invoke-CoverageReport -Module $entry.pkg -TestProject $testProject -ResultsRoot $resultsRoot
        $counts = Get-ModuleCoverage -Module $entry.pkg -Report $file -IncludeLocations:([bool]$ReportOutput)
        if ($CompareLegacy) {
            $legacy = Get-LegacyCoverage -Prefix $entry.prefix -Report $file
            Write-Host "[comparison] $($entry.pkg): legacy $($legacy.Covered)/$($legacy.Valid); unique $($counts.Covered)/$($counts.Valid)"
        }
        $rate = $counts.Covered / $counts.Valid
        $display = ($rate * 100).ToString('0.00')
        $outcome = "[gate] $($entry.pkg): $display% ($($counts.Covered)/$($counts.Valid))"
        $row.covered = $counts.Covered
        $row.valid = $counts.Valid
        if ($rate -ge $Threshold) {
            $row.status = 'Pass'
            Write-Host "$outcome >= $([Math]::Round($Threshold * 100, 2))% PASS"
        } else {
            $row.status = 'BelowThreshold'
            Write-Host "::error::$outcome < $([Math]::Round($Threshold * 100, 2))% (own-module line threshold)"
            $failures++
        }
        if ($ReportOutput) {
            try {
                $row.rawSha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
                Export-ModuleCoveragePresentation -Module $entry.pkg -Counts $counts -Directory (Join-Path $ReportOutput 'inputs') -Root $Root -TrackedPaths $trackedPaths
                $row.input = "inputs/$($entry.pkg).xml"
                $row.inputSha256 = (Get-FileHash -LiteralPath (Join-Path $ReportOutput $row.input) -Algorithm SHA256).Hash
                $row.presentationStatus = 'Ready'
            } catch {
                $row.presentationStatus = 'ExportError'
                $row.input = $null
                $row.inputSha256 = $null
                $presentationErrors++
                Write-Host "::error::$($entry.pkg): coverage presentation export failed (see log): $($_.Exception.Message)"
            }
        }
    } catch {
        Write-Host "::error::$($entry.pkg): $($_.Exception.Message)"
        $failures++
    } finally {
        if ($ReportOutput) { $presentationRows.Add($row) }
    }
}

if ($ReportOutput) {
    Write-CoveragePresentationManifest -Output $ReportOutput -Root $Root -Threshold $Threshold -Rows $presentationRows.ToArray()
    if ($presentationErrors -gt 0) { Write-Host "::error::[coverage presentation] $presentationErrors export(s) failed" }
}
if ($failures -gt 0) {
    Write-Host "::error::[gate] $failures package(s) below threshold or broken; reports retained in $resultsRoot"
    exit 1
}
Remove-Item -LiteralPath $resultsRoot -Recurse -Force
Write-Host "[gate] all packages at or above $([Math]::Round($Threshold * 100, 2))% lines"
