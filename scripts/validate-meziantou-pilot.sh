#!/usr/bin/env bash
# Copyright (c) ResulTus. All rights reserved.
# Compile a deliberate rule violation and inspect the exact candidate package/consumer graph.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
feed="$(cd "${1:?Usage: validate-meziantou-pilot.sh <candidate-feed-directory>}" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

project_dir="$root/src/ResulTus.Mapper"
version="$(python3 - "$project_dir/ResulTus.Mapper.csproj" <<'PY'
import sys
import xml.etree.ElementTree as ET

version = ET.parse(sys.argv[1]).getroot().findtext("./PropertyGroup/Version")
if not version:
    raise SystemExit("Mapper package version missing")
print(version)
PY
)"
package="$feed/ResulTus.Mapper.$version.nupkg"

python3 - "$package" <<'PY'
import sys
import xml.etree.ElementTree as ET
import zipfile

with zipfile.ZipFile(sys.argv[1]) as package:
    manifest = ET.fromstring(package.read("ResulTus.Mapper.nuspec"))
    dependencies = [
        item.get("id", "")
        for item in manifest.iter()
        if item.tag.rsplit("}", 1)[-1] == "dependency"
    ]
    if any("meziantou" in name.lower() for name in dependencies + package.namelist()):
        raise SystemExit("Meziantou is present in the published dependency or file surface")
    print("Candidate package contains no Meziantou files or dependencies.")
PY

# Reproduce the actual pilot project and repository-level configuration outside the worktree.
# The same project and analyzer reference are used in both the negative and corrected builds.
fixture_root="$work/pilot"
fixture="$fixture_root/src/ResulTus.Mapper"
mkdir -p "$fixture" "$fixture_root/assets/branding"
cp "$root"/{global.json,.editorconfig,Directory.Build.props,Directory.Build.targets,Directory.Packages.props} "$fixture_root/"
cp "$root/assets/branding/icon.png" "$fixture_root/assets/branding/"
cp "$project_dir"/{ResulTus.Mapper.csproj,README.md,CHANGELOG.md} "$fixture/"
cp "$project_dir"/*.cs "$fixture/"
cat > "$fixture/AnalyzerProbe.cs" <<'CS'
// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Mapper;

internal static class AnalyzerProbe
{
    internal static bool Matches(string value) => value.Equals("R");
}
CS

# An arbitrary compiler failure does not prove that the configured analyzer executed.
# Require the promoted MA0001 diagnostic at the deliberate violating source file.
if (cd "$fixture_root" && dotnet build "$fixture/ResulTus.Mapper.csproj" -c Release -f net11.0 --disable-build-servers -m:1 -p:UseSharedCompilation=false -v:minimal) > "$work/negative.log" 2>&1; then
    cat "$work/negative.log"
    echo "Expected MA0001 to reject the fixture, but compilation succeeded." >&2
    exit 1
fi
cat "$work/negative.log"
if ! grep -Eq 'AnalyzerProbe\.cs\([^)]*\): error MA0001:' "$work/negative.log"; then
    echo "Compiler failure did not contain MA0001 at the violating source file." >&2
    exit 1
fi

# Correct the same call, then demand a clean Release compile under the same configuration.
sed -i 's/Equals("R")/Equals("R", StringComparison.Ordinal)/' "$fixture/AnalyzerProbe.cs"
(cd "$fixture_root" && dotnet build "$fixture/ResulTus.Mapper.csproj" -c Release -f net11.0 --disable-build-servers -m:1 -p:UseSharedCompilation=false -v:minimal)

# Restore the exact candidate in an isolated consumer with only the candidate feed, no ambient
# repository PackageReferences and no shared NuGet package folder.
consumer="$work/consumer"
mkdir -p "$consumer"
cp "$root/global.json" "$consumer/"
cat > "$consumer/Consumer.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="ResulTus.Mapper" Version="$version" />
  </ItemGroup>
</Project>
XML
cat > "$consumer/Program.cs" <<'CS'
using ResulTus.Mapper;

_ = new MapperAttribute();
CS
(cd "$consumer" && dotnet restore Consumer.csproj --source "$feed" --packages "$consumer/packages")
python3 - "$consumer/obj/project.assets.json" "$version" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as file:
    assets = json.load(file)
libraries = assets["libraries"]
target = assets["targets"]["net11.0"]
expected = f"resultus.mapper/{sys.argv[2]}".lower()
if not all(expected in {name.lower() for name in graph} for graph in (libraries, target)):
    raise SystemExit("The isolated consumer did not resolve the exact Mapper candidate")
if any("meziantou" in name.lower() for name in [*libraries, *target]):
    raise SystemExit("Meziantou escaped into the consumer dependency graph")
print("Isolated consumer's exact Mapper package has no Meziantou dependency.")
PY
(cd "$consumer" && dotnet build Consumer.csproj -c Release --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false -v:minimal && dotnet run --project Consumer.csproj -c Release --no-restore --no-build)
