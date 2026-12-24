param(
    [string]$Configuration = 'Release',
    [string]$ArtifactsDir
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $PSScriptRoot
$createdArtifacts = $false
if ([string]::IsNullOrWhiteSpace($ArtifactsDir)) {
    $ArtifactsDir = Join-Path ([System.IO.Path]::GetTempPath()) ("resultus-skill-pack-" + [guid]::NewGuid().ToString('N'))
    $createdArtifacts = $true
}
New-Item -ItemType Directory -Path $ArtifactsDir -Force | Out-Null
$ArtifactsDir = (Resolve-Path -LiteralPath $ArtifactsDir).Path

$packages = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Directory | Sort-Object Name
$checked = 0
$failed = 0
try {
    foreach ($package in $packages) {
        $name = $package.Name
        $project = Join-Path $package.FullName "$name.csproj"
        if (-not (Test-Path -LiteralPath $project)) {
            Write-Error "Missing project $project"
            $failed++
            continue
        }

        $versionLine = Select-String -LiteralPath $project -Pattern '<Version>(.*?)</Version>' | Select-Object -First 1
        if (-not $versionLine) {
            Write-Error "$project has no Version element"
            $failed++
            continue
        }
        $version = $versionLine.Matches[0].Groups[1].Value
        $skillsDir = Join-Path $package.FullName 'skills'
        if (-not (Test-Path -LiteralPath $skillsDir -PathType Container)) {
            Write-Error "$name has no skills directory"
            $failed++
            continue
        }
        $skillFolders = @(Get-ChildItem -LiteralPath $skillsDir -Directory)
        if ($skillFolders.Count -eq 0) {
            Write-Error "$name has no skills/<name>/SKILL.md folders"
            $failed++
            continue
        }

        & dotnet pack $project -c $Configuration -o $ArtifactsDir --nologo -v q | Out-Null
        if ($LASTEXITCODE -ne 0) {
            Write-Error "dotnet pack failed for $name"
            $failed++
            continue
        }

        $nupkg = Join-Path $ArtifactsDir "$name.$version.nupkg"
        if (-not (Test-Path -LiteralPath $nupkg)) {
            Write-Error "Missing packed artifact $nupkg"
            $failed++
            continue
        }

        $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkg)
        try {
            $entries = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
            $packageFailed = $false
            foreach ($skill in $skillFolders) {
                $skillFile = Join-Path $skill.FullName 'SKILL.md'
                if (-not (Test-Path -LiteralPath $skillFile)) {
                    Write-Error "$($skill.FullName) is missing SKILL.md"
                    $packageFailed = $true
                    continue
                }
                foreach ($file in Get-ChildItem -LiteralPath $skill.FullName -Recurse -File) {
                    $relative = $file.FullName.Substring($package.FullName.Length + 1).Replace('\', '/')
                    if ($entries -notcontains $relative) {
                        Write-Error "$nupkg is missing $relative"
                        $packageFailed = $true
                    }
                }
            }
            if ($packageFailed) {
                $failed++
            } else {
                $checked++
            }
        } finally {
            $zip.Dispose()
        }
    }
} finally {
    if ($createdArtifacts) {
        Remove-Item -LiteralPath $ArtifactsDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

if ($failed -gt 0) {
    Write-Error "verify-package-skills: $failed package(s) failed, $checked passed"
    exit 1
}

Write-Output "verify-package-skills: $checked packages contain their skills files"
