#!/usr/bin/env bash
# Copyright (c) ResulTus. All rights reserved.
# Disposable, read-only demonstration of the release preflight mixed package graph.
set -euo pipefail
: "${PACKAGE_ID:?Expected a package selected by the workflow matrix}"
: "${GITHUB_SHA:?Expected the checked-out GitHub Actions commit}"
: "${RUNNER_TEMP:?Expected an isolated GitHub Actions temporary directory}"
case "$PACKAGE_ID" in
  ResulTus.Contracts|ResulTus.Contracts.Mediator|ResulTus.Validation.FluentValidation) ;;
  *) echo 'Unrecognized package.' >&2; exit 1 ;;
esac
project="src/$PACKAGE_ID/$PACKAGE_ID.csproj"
tmp="$(mktemp -d "$RUNNER_TEMP/mixed-proof.XXXXXXXX")"
cp "$project" "$tmp/original.csproj"
trap 'cp "$tmp/original.csproj" "$project"; rm -rf "$tmp"' EXIT
version="$(python3 - "$project" <<'PY'
import sys, xml.etree.ElementTree as ET
version = ET.parse(sys.argv[1]).getroot().findtext('./PropertyGroup/Version')
if not version or '-' in version:
    raise SystemExit('Expected stable three-part project version')
print(version)
PY
)"
fixture_version="$version-q331.$GITHUB_RUN_ID.$GITHUB_RUN_ATTEMPT"
mkdir -p "$tmp/baseline" "$tmp/candidate" "$tmp/stage/$PACKAGE_ID"
# Both builds use the same source. Only package identity changes; package validation is
# disabled solely for these disposable, unpublished synthetic packages.
dotnet pack "$project" -c Release -o "$tmp/baseline" -p:EnablePackageValidation=false
python3 - "$project" "$version" "$fixture_version" <<'PY'
from pathlib import Path
import sys
p = Path(sys.argv[1]); text = p.read_text(encoding='utf-8')
old = f'<Version>{sys.argv[2]}</Version>'
if text.count(old) != 1: raise SystemExit('Unexpected project version declaration')
p.write_text(text.replace(old, f'<Version>{sys.argv[3]}</Version>'), encoding='utf-8')
PY
dotnet pack "$project" -c Release -o "$tmp/candidate" -p:EnablePackageValidation=false
baseline="$tmp/baseline/$PACKAGE_ID.$version.nupkg"
candidate="$tmp/candidate/$PACKAGE_ID.$fixture_version.nupkg"
python3 - "$baseline" "$candidate" <<'PY'
import sys, zipfile, xml.etree.ElementTree as ET

def dependencies(path):
    with zipfile.ZipFile(path) as archive:
        names = [name for name in archive.namelist() if name.endswith('.nuspec')]
        if len(names) != 1: raise ValueError('Expected exactly one nuspec')
        root = ET.fromstring(archive.read(names[0]))
        return sorted((e.attrib.get('targetFramework', ''), d.attrib.get('id', ''),
                       d.attrib.get('version', ''), d.attrib.get('exclude', ''))
                      for e in root.iter() if e.tag.rsplit('}', 1)[-1] == 'group'
                      for d in e if d.tag.rsplit('}', 1)[-1] == 'dependency')
a, b = dependencies(sys.argv[1]), dependencies(sys.argv[2])
if not a or a != b: raise SystemExit(f'Candidate changed dependency graph: {a!r} != {b!r}')
print('Baseline and unpublished candidate declare identical per-framework dependency ranges:')
for row in b: print(row)
PY
cp "$candidate" "$tmp/stage/$PACKAGE_ID/"
python3 - "$tmp/manifest.json" "$PACKAGE_ID" "$fixture_version" <<'PY'
import json, sys
with open(sys.argv[1], 'w', encoding='utf-8') as file:
    json.dump([f'{sys.argv[2]}-v{sys.argv[3]}'], file)
PY
# The overlay contains exactly one candidate; all other packages must come from NuGet.org.
# Consumer.VerifyRestore additionally rejects project references and proves candidate bytes.
dotnet run --project scripts/ReleaseVerification -c Release -- batch-check-consumers \
  "$tmp/manifest.json" "$GITHUB_SHA" "$tmp/stage"
