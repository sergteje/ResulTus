# Coverage gate (PowerShell): per-package >=90% lines, measured per module.
# Excluded deliberately: Analyzers and SourceGenerators (contract-driven coverage).
param(
    [string]$Root = (Split-Path $PSScriptRoot -Parent),
    [double]$Threshold = 0.90,
    [switch]$CompareLegacy
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage-report.ps1')
$projects = @(
    @{ pkg = 'ResulTus';                 prefix = 'ResulTus/';                 tests = 'tests/ResulTus.Tests/ResulTus.Tests.csproj' },
    @{ pkg = 'ResulTus.Extensions';      prefix = 'ResulTus.Extensions/';      tests = 'tests/ResulTus.Extensions.Tests/ResulTus.Extensions.Tests.csproj' },
    @{ pkg = 'ResulTus.Collections';     prefix = 'ResulTus.Collections/';     tests = 'tests/ResulTus.Collections.Tests/ResulTus.Collections.Tests.csproj' },
    @{ pkg = 'ResulTus.Serialization';   prefix = 'ResulTus.Serialization/';   tests = 'tests/ResulTus.Serialization.Tests/ResulTus.Serialization.Tests.csproj' },
    @{ pkg = 'ResulTus.AspNetCore';      prefix = 'ResulTus.AspNetCore/';      tests = 'tests/ResulTus.AspNetCore.Tests/ResulTus.AspNetCore.Tests.csproj' },
    @{ pkg = 'ResulTus.HttpClient';      prefix = 'ResulTus.HttpClient/';      tests = 'tests/ResulTus.HttpClient.Tests/ResulTus.HttpClient.Tests.csproj' },
    @{ pkg = 'ResulTus.Logging';         prefix = 'ResulTus.Logging/';         tests = 'tests/ResulTus.Logging.Tests/ResulTus.Logging.Tests.csproj' },
    @{ pkg = 'ResulTus.Diagnostics';     prefix = 'ResulTus.Diagnostics/';     tests = 'tests/ResulTus.Diagnostics.Tests/ResulTus.Diagnostics.Tests.csproj' },
    @{ pkg = 'ResulTus.Validation';      prefix = 'ResulTus.Validation/';      tests = 'tests/ResulTus.Validation.Tests/ResulTus.Validation.Tests.csproj' },
    @{ pkg = 'ResulTus.Testing';         prefix = 'ResulTus.Testing/';         tests = 'tests/ResulTus.Testing.Tests/ResulTus.Testing.Tests.csproj' },
    @{ pkg = 'ResulTus.Validation.FluentValidation'; prefix = 'ResulTus.Validation.FluentValidation/'; tests = 'tests/ResulTus.Validation.Tests/ResulTus.Validation.Tests.csproj' },
    @{ pkg = 'ResulTus.Mediator'; prefix = 'ResulTus.Mediator/'; tests = 'tests/ResulTus.Mediator.Tests/ResulTus.Mediator.Tests.csproj' },
    @{ pkg = 'ResulTus.Union'; prefix = 'ResulTus.Union/'; tests = 'tests/ResulTus.Union.Tests/ResulTus.Union.Tests.csproj' },
    @{ pkg = 'ResulTus.Contracts'; prefix = 'ResulTus.Contracts/'; tests = 'tests/ResulTus.Contracts.Tests/ResulTus.Contracts.Tests.csproj' },
    @{ pkg = 'ResulTus.Contracts.Mediator'; prefix = 'ResulTus.Contracts.Mediator/'; tests = 'tests/ResulTus.Contracts.Mediator.Tests/ResulTus.Contracts.Mediator.Tests.csproj' },
    @{ pkg = 'ResulTus.Resilience'; prefix = 'ResulTus.Resilience/'; tests = 'tests/ResulTus.Resilience.Tests/ResulTus.Resilience.Tests.csproj' },
    @{ pkg = 'ResulTus.Resilience.DependencyInjection'; prefix = 'ResulTus.Resilience.DependencyInjection/'; tests = 'tests/ResulTus.Resilience.DependencyInjection.Tests/ResulTus.Resilience.DependencyInjection.Tests.csproj' },
    @{ pkg = 'ResulTus.Workflow'; prefix = 'ResulTus.Workflow/'; tests = 'tests/ResulTus.Workflow.Tests/ResulTus.Workflow.Tests.csproj' },
    @{ pkg = 'ResulTus.Mapper'; prefix = 'ResulTus.Mapper/'; tests = 'tests/ResulTus.Mapper.Tests/ResulTus.Mapper.Tests.csproj' }
)


$tempRoot = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [IO.Path]::GetTempPath() }
$resultsRoot = Join-Path $tempRoot "resultus-coverage-$([Guid]::NewGuid().ToString('N'))"
[void](New-Item -ItemType Directory -Path $resultsRoot)
$failures = 0
foreach ($entry in $projects) {
    $testProject = Join-Path $Root $entry.tests
    try {
        $file = Invoke-CoverageReport -Module $entry.pkg -TestProject $testProject -ResultsRoot $resultsRoot
        $counts = Get-ModuleCoverage -Module $entry.pkg -Report $file
        if ($CompareLegacy) {
            $legacy = Get-LegacyCoverage -Prefix $entry.prefix -Report $file
            Write-Host "[comparison] $($entry.pkg): legacy $($legacy.Covered)/$($legacy.Valid); unique $($counts.Covered)/$($counts.Valid)"
        }
        $rate = $counts.Covered / $counts.Valid
        $display = ($rate * 100).ToString('0.00')
        $outcome = "[gate] $($entry.pkg): $display% ($($counts.Covered)/$($counts.Valid))"
        if ($rate -ge $Threshold) {
            Write-Host "$outcome >= $([Math]::Round($Threshold * 100, 2))% PASS"
        } else {
            Write-Host "::error::$outcome < $([Math]::Round($Threshold * 100, 2))% (own-module line threshold)"
            $failures++
        }
    } catch {
        Write-Host "::error::$($entry.pkg): $($_.Exception.Message)"
        $failures++
    }
}

if ($failures -gt 0) {
    Write-Host "::error::[gate] $failures package(s) below threshold or broken; reports retained in $resultsRoot"
    exit 1
}
Remove-Item -LiteralPath $resultsRoot -Recurse -Force
Write-Host "[gate] all packages at or above $([Math]::Round($Threshold * 100, 2))% lines"
