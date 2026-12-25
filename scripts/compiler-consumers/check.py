#!/usr/bin/env python3
"""Verify the stock SDK compiler's actual selection and execution of packed ResulTus analyzers."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys

COMPILER_PACKAGES = [
    "ResulTus.Analyzers",
    "ResulTus.SourceGenerators",
    "ResulTus.Mediator.SourceGenerators",
    "ResulTus.Mapper.SourceGenerators",
    "ResulTus.Union.SourceGenerators",
    "ResulTus.Contracts.SourceGenerators",
]
RUNTIME_PACKAGES = [
    "ResulTus", "ResulTus.Mediator", "ResulTus.Mapper", "ResulTus.Union", "ResulTus.Contracts",
]
HERE = Path(__file__).resolve().parent
SHARED = HERE.parent / "packed-consumers"


def run(args, cwd=None, *, expected_failure=False):
    result = subprocess.run(args, cwd=cwd, text=True, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, check=False)
    print(f"+ {' '.join(map(str, args))}", flush=True)
    print(result.stdout, end="", flush=True)
    if expected_failure:
        if result.returncode == 0:
            raise RuntimeError("The unsupported compiler unexpectedly built the generated API fixture.")
    elif result.returncode != 0:
        raise RuntimeError(f"Command failed with exit code {result.returncode}")
    return result.stdout


def select_sdk(work, sdk_line):
    installed = run(["dotnet", "--list-sdks"], work)
    choices = []
    for line in installed.splitlines():
        match = re.fullmatch(r"(\d+\.\d+\.\d+) \[(.+)\]", line.strip())
        if match and match[1].startswith(sdk_line + "."):
            choices.append((match[1], Path(match[2])))
    if not choices:
        raise RuntimeError(f"Stock SDK {sdk_line}.x was not installed.")
    version, sdk_root = max(choices, key=lambda pair: tuple(map(int, pair[0].split("."))))
    (work / "global.json").write_text(json.dumps({
        "sdk": {"version": version, "rollForward": "disable", "allowPrerelease": False}
    }), encoding="utf-8")
    actual = run(["dotnet", "--version"], work).strip()
    if actual != version:
        raise RuntimeError(f"Requested SDK {version}, selected {actual}")
    compiler = sdk_root / version / "Roslyn" / "bincore" / "csc.dll"
    output = run(["dotnet", "exec", str(compiler), "-version"], work)
    match = re.search(r"\b(\d+)\.(\d+)\.\d+", output)
    if not match:
        raise RuntimeError(f"Could not identify C# compiler for SDK {actual}")
    return actual, (int(match[1]), int(match[2]))


def verify_analyzers(manifest, cache, supported):
    if not manifest.is_file():
        raise RuntimeError("CoreCompile did not reach the analyzer-selection capture.")
    paths = [Path(line.strip()).resolve() for line in manifest.read_text(encoding="utf-8-sig").splitlines()
             if line.strip()]
    for package in COMPILER_PACKAGES:
        matching = [path for path in paths if path.name.casefold() == (package + ".dll").casefold()]
        if supported:
            if len(matching) != 1:
                raise RuntimeError(f"{package}: expected exactly one selected analyzer, found {matching}")
            path = matching[0]
            relative = path.relative_to(cache.resolve())
            if (not path.is_file() or relative.parts[0].casefold() != package.casefold()
                    or relative.parts[-5:] != ("analyzers", "dotnet", "roslyn5.12", "cs", package + ".dll")):
                raise RuntimeError(f"{package}: selected unexpected asset {path}")
            print(f"Selected {package}: {relative}")
        elif matching:
            raise RuntimeError(f"{package}: unsupported compiler selected an unexpected asset {matching}")
        else:
            print(f"Not selected by unsupported compiler: {package}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--feed", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--sdk", choices=["8.0", "9.0", "10.0", "11.0"], required=True)
    parser.add_argument("--tfm", choices=["net8.0", "net9.0", "net10.0", "net11.0"], required=True)
    args = parser.parse_args()
    feed, work = args.feed.resolve(), args.work.resolve()
    supported = args.sdk == "11.0"

    run([sys.executable, str(SHARED / "prepare.py"), "--feed", str(feed), "--work", str(work),
         "--tfm", args.tfm, "--fixture", str(HERE / "fixture"),
         "--packages", ",".join(RUNTIME_PACKAGES + COMPILER_PACKAGES)])
    sdk_version, compiler_version = select_sdk(work, args.sdk)
    if (compiler_version >= (5, 12)) != supported:
        raise RuntimeError(f"SDK {sdk_version} selected compiler {compiler_version}; "
                           "the documented compatibility matrix must be reviewed.")

    project = work / "Consumer" / "Consumer.csproj"
    cache = work / "packages"
    manifest = project.parent / "selected-analyzers.txt"
    # This fixture-only target records the actual compiler input, not the list of package assets
    # merely present on disk. It adds no analyzer reference of its own.
    (project.parent / "Directory.Build.targets").write_text('''<Project>
  <Target Name="CaptureCompilerConsumerAnalyzerSelection" BeforeTargets="CoreCompile">
    <WriteLinesToFile File="$(MSBuildProjectDirectory)/selected-analyzers.txt"
                      Lines="@(Analyzer->'%(FullPath)')" Overwrite="true" />
  </Target>
</Project>
''', encoding="utf-8")
    (project.parent / ".editorconfig").write_text(
        "root = true\n\n[*.cs]\ndotnet_diagnostic.RESULT001.severity = warning\n", encoding="utf-8")

    run(["dotnet", "restore", str(project), "--configfile", str(work / "NuGet.Config"),
         "--packages", str(cache)], work)
    run([sys.executable, str(SHARED / "check.py"), "--feed", str(feed), "--work", str(work),
         "--project", str(project)], work)
    build_log = run(["dotnet", "build", str(project), "-c", "Release", "--no-restore",
                     "-p:WarningsNotAsErrors=RESULT001", "-v:minimal"], work,
                    expected_failure=not supported)
    verify_analyzers(manifest, cache, supported)

    if supported:
        if not re.search(r"\bwarning RESULT001\b", build_log):
            raise RuntimeError("Packed analyzer did not emit the required RESULT001 diagnostic.")
        output = run(["dotnet", "run", "--project", str(project), "-c", "Release",
                      "--no-build", "--no-restore"], work)
        if "compiler-consumer: passed" not in output:
            raise RuntimeError("The generated API smoke did not report success.")
    else:
        # A nonzero exit alone proves nothing: require the actual missing generated implementation.
        if not re.search(r"error CS8795:.*CompilerErrors\.Missing", build_log):
            raise RuntimeError("The unsupported compiler failed for an unexpected reason.")
        print(f"SDK {sdk_version} (Roslyn {compiler_version[0]}.{compiler_version[1]}) "
              "is intentionally unsupported for ResulTus compiler packages: use SDK 11 with "
              "Roslyn 5.12 or later, even when targeting an earlier runtime.")


if __name__ == "__main__":
    main()
