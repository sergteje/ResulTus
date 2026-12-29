# Presentation-only export of the exact unique locations already validated by the gate.
# Do not aggregate unrelated package nodes, methods repeated in class summaries, or extra TFMs.

function Get-CoverageSourcePaths {
    param([string]$Root)
    $paths = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $tracked = @(git -C $Root ls-files -- src)
    if ($LASTEXITCODE -ne 0) { throw 'Could not list tracked source files for coverage presentation' }
    foreach ($path in $tracked) {
        if ($path -match '^src/[^/]+/.+\.cs$') { [void]$paths.Add($path) }
    }
    return ,$paths
}

function Get-CoveragePresentationPath {
    param(
        [string]$Module, [string]$Filename, [string]$Root,
        [System.Collections.Generic.HashSet[string]]$TrackedPaths,
        [System.Collections.Generic.HashSet[string]]$UsedPaths
    )
    $rootPrefix = [IO.Path]::GetFullPath($Root).Replace('\', '/').TrimEnd('/') + '/'
    $candidate = $Filename
    $mapped = $false
    if ($candidate.StartsWith($rootPrefix, [StringComparison]::Ordinal)) {
        $candidate = $candidate.Substring($rootPrefix.Length)
        $mapped = $true
    } elseif ($candidate.StartsWith('/_/', [StringComparison]::Ordinal)) {
        # SourceLink's deterministic build prefix.
        $candidate = $candidate.Substring(3)
        $mapped = $true
    } elseif ($candidate -notmatch '(^/|^[A-Za-z]:|://)') {
        if ($candidate.StartsWith("$Module/", [StringComparison]::Ordinal)) {
            $candidate = "src/$candidate"
        } elseif (-not $candidate.StartsWith('src/', [StringComparison]::Ordinal)) {
            $candidate = "src/$Module/$candidate"
        }
        $mapped = $true
    }
    if ($mapped -and $candidate -notmatch '(^|/)\.\.?(/|$)' -and
        $candidate.StartsWith("src/$Module/", [StringComparison]::Ordinal) -and
        $TrackedPaths.Contains($candidate) -and $UsedPaths.Add($candidate)) {
        return $candidate
    }
    # Unknown, absolute, or aliasing source paths must never expose runner paths or merge
    # distinct keys used by the gate. Keep their distinct line locations, without source text.
    $hash = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($Filename))).ToLowerInvariant()
    $opaque = "unmapped/$Module/$hash.cs"
    if (-not $UsedPaths.Add($opaque)) { throw "Duplicate presentation path for $Module" }
    return $opaque
}

function Export-ModuleCoveragePresentation {
    param([string]$Module, $Counts, [string]$Directory, [string]$Root,
        [System.Collections.Generic.HashSet[string]]$TrackedPaths)
    $path = Join-Path $Directory "$Module.xml"
    $settings = [System.Xml.XmlWriterSettings]::new()
    $settings.Indent = $true
    $writer = [System.Xml.XmlWriter]::Create($path, $settings)
    $usedPaths = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    try {
        $writer.WriteStartDocument()
        $writer.WriteStartElement('coverage')
        $writer.WriteAttributeString('line-rate', ($Counts.Covered / $Counts.Valid).ToString([Globalization.CultureInfo]::InvariantCulture))
        $writer.WriteAttributeString('lines-valid', [string]$Counts.Valid)
        $writer.WriteAttributeString('lines-covered', [string]$Counts.Covered)
        $writer.WriteStartElement('packages')
        $writer.WriteStartElement('package')
        $writer.WriteAttributeString('name', $Module)
        $writer.WriteStartElement('classes')
        $filenames = [string[]]@($Counts.Locations.Keys)
        [Array]::Sort($filenames, [StringComparer]::Ordinal)
        foreach ($filename in $filenames) {
            $source = Get-CoveragePresentationPath $Module $filename $Root $TrackedPaths $usedPaths
            $writer.WriteStartElement('class')
            $writer.WriteAttributeString('name', $source)
            $writer.WriteAttributeString('filename', $source)
            $writer.WriteStartElement('methods')
            $writer.WriteEndElement()
            $writer.WriteStartElement('lines')
            $numbers = [int[]]@($Counts.Locations[$filename].Keys)
            [Array]::Sort($numbers)
            foreach ($number in $numbers) {
                $writer.WriteStartElement('line')
                $writer.WriteAttributeString('number', [string]$number)
                $writer.WriteAttributeString('hits', $(if ($Counts.Locations[$filename][$number]) { '1' } else { '0' }))
                $writer.WriteEndElement()
            }
            $writer.WriteEndElement() # lines
            $writer.WriteEndElement() # class
        }
        $writer.WriteEndElement() # classes
        $writer.WriteEndElement() # package
        $writer.WriteEndElement() # packages
        $writer.WriteEndElement() # coverage
        $writer.WriteEndDocument()
    } finally { $writer.Dispose() }

    # Verify the derived Cobertura can be parsed by precisely the same gate calculator
    # and preserves every counted location. The JSON summary still carries the raw counts.
    $exported = Get-ModuleCoverage -Module $Module -Report $path
    if ($exported.Valid -ne $Counts.Valid -or $exported.Covered -ne $Counts.Covered) {
        throw "$Module presentation does not preserve gate counts"
    }
}

function Initialize-CoveragePresentation {
    param([string]$Output)
    # A previous invocation must never populate a current report. No recursive globbing
    # or destructive cleanup of an arbitrary user-supplied path.
    if (Test-Path -LiteralPath $Output) { throw 'Coverage report output already exists; choose a fresh directory' }
    [void](New-Item -ItemType Directory -Path (Join-Path $Output 'inputs') -ErrorAction Stop)
}

function Write-CoveragePresentationManifest {
    param([string]$Output, [string]$Root, [double]$Threshold, [object[]]$Rows)
    $commit = git -C $Root rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40,64}$') { throw 'Cannot identify coverage source commit' }
    $manifest = [ordered]@{
        schemaVersion = 1
        commit = $commit
        framework = 'net10.0'
        configuration = 'Release'
        threshold = $Threshold
        runId = $env:GITHUB_RUN_ID
        runAttempt = $env:GITHUB_RUN_ATTEMPT
        calculation = 'own-module unique source-file/line; any positive hit'
        packages = @($Rows)
    }
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $Output 'gate-summary.json') -Encoding utf8
}
