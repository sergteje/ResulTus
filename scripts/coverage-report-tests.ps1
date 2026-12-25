# Deterministic fixtures; no real dotnet tests or collector required.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage-report.ps1')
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

$root = Join-Path ([IO.Path]::GetTempPath()) "coverage-fixtures-$([Guid]::NewGuid().ToString('N'))"
[void](New-Item -ItemType Directory -Path $root)
try {
    $report = Join-Path $root 'coverage.cobertura.xml'
    $sample = @'
<coverage><packages>
  <package name="ResulTus"><classes>
    <class filename="ResulTus/A.cs">
      <methods><method><lines><line number="10" hits="1"/></lines></method></methods>
      <lines><line number="10" hits="1"/><line number="11" hits="0"/></lines>
    </class>
  </classes></package>
  <package name="ResulTus.Validation"><classes>
    <class filename="src\ResulTus.Validation\A.cs"><lines><line hits="0" number="10"/><line number="11" hits="0"/></lines></class>
    <class filename="src/ResulTus.Validation/./A.cs"><lines><line hits="1" number="10"/></lines></class>
    <class filename="src/ResulTus.Validation/B.cs"><methods><method><lines><line hits="3" number="10"/><line hits="0" number="10"/></lines></method></methods></class>
  </classes></package>
  <package name="ResulTus.Validation.FluentValidation"><classes>
    <class filename="src/ResulTus.Validation.FluentValidation/A.cs"><lines><line number="22" hits="1"/></lines></class>
  </classes></package>
</packages></coverage>
'@
    [IO.File]::WriteAllText($report, $sample)
    $core = Get-ModuleCoverage 'ResulTus' $report
    Assert-Equal $core.Covered 1
    Assert-Equal $core.Valid 2
    $legacyReport = Join-Path $root 'legacy-core.xml'
    [IO.File]::WriteAllText($legacyReport, '<coverage><packages><package name="ResulTus"><classes><class filename="ResulTus/A.cs"><methods><method><lines><line number="10" hits="1"/></lines></method></methods><lines><line number="10" hits="1"/><line number="11" hits="0"/></lines></class></classes></package></packages></coverage>')
    $legacy = Get-LegacyCoverage 'ResulTus/' $legacyReport
    Assert-Equal $legacy.Covered 2
    Assert-Equal $legacy.Valid 3
    $validation = Get-ModuleCoverage 'ResulTus.Validation' $report
    Assert-Equal $validation.Covered 2
    Assert-Equal $validation.Valid 3
    $fluent = Get-ModuleCoverage 'ResulTus.Validation.FluentValidation' $report
    Assert-Equal $fluent.Covered 1
    Assert-Equal $fluent.Valid 1
    Expect-Failure { Get-ModuleCoverage 'Other.Module' $report } 'missing own-module'

    # Stale and unrelated reports outside a module's fresh results directory cannot pass.
    Expect-Failure { Invoke-CoverageReport 'ResulTus' 'stub.csproj' $root { 0 } } 'found 0'
    Expect-Failure { Invoke-CoverageReport 'ResulTus' 'stub.csproj' $root {
        param($project, $dir)
        [IO.File]::WriteAllText((Join-Path $dir 'coverage.cobertura.xml'), $sample)
        1
    } } 'exit 1'
    Expect-Failure { Invoke-CoverageReport 'ResulTus' 'stub.csproj' $root {
        param($project, $dir)
        foreach ($name in @('a', 'b')) {
            $folder = Join-Path $dir $name
            [void](New-Item -ItemType Directory -Path $folder)
            $file = Join-Path $folder 'coverage.cobertura.xml'
            [IO.File]::WriteAllText($file, $sample)
            [IO.File]::SetLastWriteTimeUtc($file, [datetime]'2026-01-01')
        }
        0
    } } 'found 2'

    # Same test project/module simultaneously; identical timestamps, distinct reports.
    $helper = Join-Path $PSScriptRoot 'coverage-report.ps1'
    $jobs = @(1..2 | ForEach-Object {
        Start-ThreadJob -ArgumentList $helper, $root, $sample -ScriptBlock {
            param($helper, $root, $sample)
            $ErrorActionPreference = 'Stop'
            . $helper
            Invoke-CoverageReport 'ResulTus.Validation' 'shared.csproj' $root {
                param($project, $dir)
                $file = Join-Path $dir 'coverage.cobertura.xml'
                [IO.File]::WriteAllText($file, $sample)
                [IO.File]::SetLastWriteTimeUtc($file, [datetime]'2026-01-01')
                0
            }
        }
    })
    try {
        $paths = @($jobs | Receive-Job -Wait -ErrorAction Stop)
        Assert-Equal $paths.Count 2
        if ($paths[0] -eq $paths[1]) { throw 'Parallel invocations selected the same report' }
        foreach ($path in $paths) { Assert-Equal (Get-ModuleCoverage 'ResulTus.Validation' $path).Valid 3 }
    } finally { $jobs | Remove-Job -Force }

    [IO.File]::WriteAllText($report, '<coverage>')
    Expect-Failure { Get-ModuleCoverage 'ResulTus' $report } 'invalid coverage report'
    [IO.File]::WriteAllText($report, '<coverage><packages><package name="ResulTus"><classes><class filename="A.cs"><lines/></class></classes></package></packages></coverage>')
    Expect-Failure { Get-ModuleCoverage 'ResulTus' $report } 'no own-module lines'
    [IO.File]::WriteAllText($report, '<coverage><packages><package name="ResulTus"><classes><class filename="A.cs"><lines><line number="abc" hits="1"/></lines></class></classes></package></packages></coverage>')
    Expect-Failure { Get-ModuleCoverage 'ResulTus' $report } 'invalid line number'
    Expect-Failure { Get-ModuleCoverage 'ResulTus' (Join-Path $root 'missing.xml') } 'invalid coverage report'

    # Exercise exact 90%, a below-threshold ratio which rounds to 90.00%, and raw counts.
    foreach ($pair in @(@(9, 10), @(89996, 100000))) {
        $lines = [Text.StringBuilder]::new()
        for ($i = 1; $i -le $pair[1]; $i++) {
            $hits = if ($i -le $pair[0]) { 1 } else { 0 }
            [void]$lines.Append("<line number='$i' hits='$hits'/>")
        }
        [IO.File]::WriteAllText($report, "<coverage><packages><package name='ResulTus'><classes><class filename='A.cs'><lines>$lines</lines></class></classes></package></packages></coverage>")
        $counts = Get-ModuleCoverage 'ResulTus' $report
        Assert-Equal $counts.Covered $pair[0]
        Assert-Equal $counts.Valid $pair[1]
        Assert-Equal ($counts.Covered / $counts.Valid -ge 0.90) ($pair[1] -eq 10)
    }
    Write-Host '[coverage fixtures] PASS'
} finally { Remove-Item -LiteralPath $root -Recurse -Force }
