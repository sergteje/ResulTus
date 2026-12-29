#!/usr/bin/env bash
# Experimental xUnit v3/MTP async pilot; no baseline claimed without witness validation.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${1:-$(mktemp -d "${TMPDIR:-/tmp}/resultus-mutation-XXXXXXXX")}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
case "$out/" in "$root/"*) echo 'Mutation output must be outside the repository.' >&2; exit 1;; esac
if [[ -n "$(ls -A "$out")" ]]; then echo 'Mutation output directory must be empty.' >&2; exit 1; fi
if ! git -C "$root" diff HEAD --quiet; then echo "Commit tracked changes before running the mutation pilot." >&2; exit 1; fi
before="$(git -C "$root" diff HEAD --binary | sha256sum)"
# Use a disposable copy so Stryker cannot instrument the real checkout.
scratch="$(mktemp -d "${TMPDIR:-/tmp}/resultus-mutation-source-XXXXXXXX")"
copy="$scratch/repo"
copy_before=""
check_source() {
  local code=$?
  if [[ -n "$copy_before" ]] && [[ "$(git -C "$copy" diff HEAD --binary | sha256sum)" != "$copy_before" ]]; then
    echo "Disposable source unexpectedly changed during mutation testing." >&2
    code=1
  fi
  rm -rf -- "$scratch"
  if [[ "$(git -C "$root" diff HEAD --binary | sha256sum)" != "$before" ]]; then
    echo 'Tracked source changed during mutation testing.' >&2
    exit 1
  fi
  exit "$code"
}
trap check_source EXIT
# Clone the exact clean commit without hardlinks; only copied project metadata changes.
git clone --quiet --local --no-hardlinks --no-checkout "$root" "$copy"
git -C "$copy" checkout --quiet --detach "$(git -C "$root" rev-parse HEAD)"
# Pin the two build projects to the same single framework; no .cs source is changed.
python3 - "$copy" <<'PYPROJECT'
from pathlib import Path
import sys
root = Path(sys.argv[1])
for path in ('src/ResulTus/ResulTus.csproj', 'tests/ResulTus.Tests/ResulTus.Tests.csproj'):
    project = root / path
    value = project.read_text(encoding='utf-8')
    old = '<TargetFrameworks>net8.0;net9.0;net10.0;net11.0</TargetFrameworks>'
    if value.count(old) != 1:
        raise SystemExit(f'Expected the four-target project configuration in {path}')
    project.write_text(value.replace(old, '<TargetFramework>net10.0</TargetFramework>'), encoding='utf-8')
# Retain the original xUnit v3 test code and TestContext semantics in an isolated MTP host.
project = root / 'tests/ResulTus.Tests/ResulTus.Tests.csproj'
value = project.read_text(encoding='utf-8')
old = '<PackageReference Include="xunit.v3.mtp-off" />'
if value.count(old) != 1:
    raise SystemExit('Expected the xUnit v3 dependency')
value = value.replace(old, '<PackageReference Include="xunit.v3" VersionOverride="4.0.4" />')
value = value.replace('<IsTestProject>true</IsTestProject>', '<IsTestProject>true</IsTestProject>\n    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>')
value = value.replace('</Project>', '  <ItemGroup><Compile Include="Usings.cs" /><Compile Include="TryAsyncContractTests.cs" /><Compile Include="TryAsyncMapperContractTests.cs" /><Compile Include="TryResultAsyncTests.cs" /></ItemGroup>\n</Project>')
project.write_text(value, encoding='utf-8')
config = root / 'tests/ResulTus.Tests/stryker-config.json'
import json
settings = json.loads(config.read_text(encoding='utf-8'))
if settings['stryker-config']['mutate'] != ['**/Error.cs']:
    raise SystemExit('Unexpected baseline mutation scope')
settings['stryker-config']['mutate'] = ['**/Result.cs']
config.write_text(json.dumps(settings, indent=2) + '\n', encoding='utf-8')
PYPROJECT
git -C "$copy" diff HEAD --binary > "$out/single-target-project.patch"
copy_before="$(git -C "$copy" diff HEAD --binary | sha256sum)"
cd "$copy/tests/ResulTus.Tests"
{
  printf 'commit=%s\n' "$(git -C "$root" rev-parse HEAD)"
  printf 'tracked_diff_sha256=%s\n' "${before%% *}"
  printf 'target=net10.0\nconfiguration=Release\nscope=ResulTus:Result.cs;TryAsyncContractTests.cs,TryAsyncMapperContractTests.cs,TryResultAsyncTests.cs;xunit-v3-4.0.4;mtp-preview\nsource=clean-disposable-clone-single-target\n'
  printf 'sdk=%s\n' "$(dotnet --version)"
  sha256sum stryker-config.json .config/dotnet-tools.json ../../src/ResulTus/ResulTus.csproj ResulTus.Tests.csproj
} > "$out/provenance.txt"
dotnet tool restore --tool-manifest .config/dotnet-tools.json
dotnet tool list --local | tee -a "$out/provenance.txt"
dotnet stryker --break-on-initial-test-failure --config-file stryker-config.json --output "$out" --test-runner mtp --concurrency 1 --diag --log-to-file | tee "$out/run.log"
python3 "$root/scripts/verify-mutation-async-witness.py" "$out"
python3 "$root/scripts/summarize-mutation-result-pilot.py" "$out"
printf 'Mutation artifacts: %s\n' "$out"
