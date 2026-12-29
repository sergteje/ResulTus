# Structured Cobertura input and invocation-local report selection.
function Get-CoverageGateProjects {
    @(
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
}

function Invoke-CoverageReport {
    param(
        [string]$Module, [string]$TestProject, [string]$ResultsRoot,
        [scriptblock]$RunTest = {
            param($project, $directory)
            # Allocation audits retain their ordinary Release test pass; instrumentation
            # changes allocation measurements, so exclude them only from coverage.
            dotnet test $project -c Release --no-build --framework net10.0 --nologo `
                --filter 'FullyQualifiedName!~AsyncAllocationAuditTests' --collect 'XPlat Code Coverage' `
                --results-directory $directory 2>&1 | Out-Host
            return $LASTEXITCODE
        }
    )
    $directory = Join-Path $ResultsRoot "$Module-$([Guid]::NewGuid().ToString('N'))"
    [void](New-Item -ItemType Directory -Path $directory -ErrorAction Stop)
    $status = & $RunTest $TestProject $directory
    if ($status -ne 0) { throw "$Module test invocation failed (exit $status); results: $directory" }
    $reports = @(Get-ChildItem -LiteralPath $directory -Recurse -File -Filter 'coverage.cobertura.xml' -ErrorAction Stop)
    if ($reports.Count -ne 1) {
        throw "$Module expected exactly one coverage.cobertura.xml in $directory; found $($reports.Count)"
    }
    return $reports[0].FullName
}

function Get-ModuleCoverage {
    param([string]$Module, [string]$Report, [switch]$IncludeLocations)

    try {
        $settings = [System.Xml.XmlReaderSettings]::new()
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $reader = [System.Xml.XmlReader]::Create($Report, $settings)
        try {
            $document = [System.Xml.XmlDocument]::new()
            $document.XmlResolver = $null
            $document.Load($reader)
        } finally { $reader.Dispose() }

        $packages = @($document.SelectNodes('/coverage/packages/package') |
            Where-Object { $_.GetAttribute('name') -ceq $Module })
        if ($packages.Count -eq 0) { throw "missing own-module package '$Module'" }

        # Cobertura's package name is Coverlet's assembly identity. Its class summaries
        # describe executable locations; method summaries repeat many of the same entries.
        # If a class has no line summary, fall back to method lines and deduplicate them.
        $files = [System.Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
        foreach ($package in $packages) {
            foreach ($class in $package.SelectNodes('classes/class')) {
                $filename = $class.GetAttribute('filename').Replace('\', '/') -replace '(^|/)\./', '$1'
                if ([string]::IsNullOrWhiteSpace($filename)) { throw "missing class filename" }
                if (-not $files.ContainsKey($filename)) {
                    $files[$filename] = [System.Collections.Generic.Dictionary[int,bool]]::new()
                }
                $locations = $files[$filename]
                $lines = $class.SelectNodes('lines/line')
                if ($lines.Count -eq 0) { $lines = $class.SelectNodes('methods/method/lines/line') }
                foreach ($line in $lines) {
                    $number = 0
                    $hits = 0L
                    if (-not [int]::TryParse($line.GetAttribute('number'), [ref]$number) -or $number -le 0 -or
                        -not [long]::TryParse($line.GetAttribute('hits'), [ref]$hits) -or $hits -lt 0) {
                        throw "invalid line number or hits for $filename"
                    }
                    $locations[$number] = ($locations.ContainsKey($number) -and $locations[$number]) -or $hits -gt 0
                }
            }
        }

        $covered = 0
        $valid = 0
        foreach ($locations in $files.Values) {
            $valid += $locations.Count
            foreach ($hit in $locations.Values) { if ($hit) { $covered++ } }
        }
        if ($valid -eq 0) { throw 'no own-module lines traced' }
        $result = [ordered]@{ Covered = $covered; Valid = $valid }
        if ($IncludeLocations) { $result.Locations = $files }
        return [pscustomobject]$result
    } catch {
        throw "$Module invalid coverage report '$Report': $($_.Exception.Message)"
    }
}

# Informational side-by-side audit only. Preserve the previous calculation verbatim to
# explain differences on the same fresh report; never use its duplicate-weighted rate to gate.
function Get-LegacyCoverage {
    param([string]$Prefix, [string]$Report)
    $raw = [System.IO.File]::ReadAllText($Report)
    $covered = 0; $valid = 0
    foreach ($classMatch in [regex]::Matches($raw, '<class .*?</class>', 'Singleline')) {
        $filename = [regex]::Match($classMatch.Value, 'filename="([^"]+)"').Groups[1].Value
        if ($Prefix -eq 'ResulTus/') {
            if ($filename -notmatch '^ResulTus/[A-Z]' -and $filename.Contains('/')) { continue }
            if ($filename -match '^(ResulTus\.(?!Error\.cs))') { continue }
        } elseif (-not $filename.StartsWith($Prefix)) { continue }
        foreach ($lineMatch in [regex]::Matches($classMatch.Value, '<line number="\d+" hits="(\d+)')) {
            $valid++
            if ([int]$lineMatch.Groups[1].Value -gt 0) { $covered++ }
        }
    }
    return [pscustomobject]@{ Covered = $covered; Valid = $valid }
}
