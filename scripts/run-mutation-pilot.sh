#!/usr/bin/env bash
# Core Error pilot, never a package-wide mutation score or a publish step.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${1:-$(mktemp -d "${TMPDIR:-/tmp}/resultus-mutation-XXXXXXXX")}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
case "$out/" in "$root/"*) echo 'Mutation output must be outside the repository.' >&2; exit 1;; esac
if [[ -n "$(ls -A "$out")" ]]; then echo 'Mutation output directory must be empty.' >&2; exit 1; fi
before="$(git -C "$root" diff HEAD --binary | sha256sum)"
check_source() {
  local code=$?
  if [[ "$(git -C "$root" diff HEAD --binary | sha256sum)" != "$before" ]]; then
    echo 'Tracked source changed during mutation testing.' >&2
    exit 1
  fi
  exit "$code"
}
trap check_source EXIT
cd "$root/tests/ResulTus.Tests"
{
  printf 'commit=%s\n' "$(git -C "$root" rev-parse HEAD)"
  printf 'tracked_diff_sha256=%s\n' "${before%% *}"
  printf 'target=net10.0\nconfiguration=Release\nscope=ResulTus:Error.cs\n'
  printf 'sdk=%s\n' "$(dotnet --version)"
  sha256sum stryker-config.json .config/dotnet-tools.json
} > "$out/provenance.txt"
dotnet tool restore --tool-manifest .config/dotnet-tools.json
dotnet tool list --local | tee -a "$out/provenance.txt"
dotnet stryker --config-file stryker-config.json --output "$out" | tee "$out/run.log"
python3 "$root/scripts/summarize-mutation-pilot.py" "$out"
printf 'Mutation artifacts: %s\n' "$out"
