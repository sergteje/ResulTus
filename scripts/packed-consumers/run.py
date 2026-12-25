"""Restore/build/run the isolated candidate consumers, including analyzer and native checks."""
import argparse
import os
from pathlib import Path, PureWindowsPath
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET

from check import check
from pack import ROOT, feed_packages
from prepare import FIXTURE, prepare

AOT = ROOT / "samples/AotSmoke"
FRAMEWORKS = ("net8.0", "net9.0", "net10.0", "net11.0")


def execute(command, cwd, diagnostics, label, env, expected_diagnostic=None):
    """Stream diagnostics to Actions and retain text on failure (including expected errors)."""
    print("+", " ".join(str(part) for part in command), flush=True)
    with (diagnostics / f"{label}.log").open("w") as log:
        process = subprocess.Popen([str(part) for part in command], cwd=cwd, env=env,
                                   stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                   text=True, errors="replace")
        for line in process.stdout:
            print(line, end="", flush=True)
            log.write(line)
        code = process.wait()
    if expected_diagnostic:
        content = log_path(diagnostics, label).read_text(errors="replace")
        errors = set(re.findall(r"\berror ([A-Z]+[0-9]+)\b", content))
        if code == 0 or errors != {expected_diagnostic}:
            raise RuntimeError(f"Expected only {expected_diagnostic}, got exit {code}, {errors}")
    elif code != 0:
        raise subprocess.CalledProcessError(code, command)


def log_path(diagnostics, label):
    return diagnostics / f"{label}.log"


def run_consumer(feed, work, diagnostics, tfm, kind, runtime):
    fixture = FIXTURE
    package_names = None
    aspnet = True
    if kind == "analyzer":
        fixture = FIXTURE.parent / "Analyzer"
        package_names = ["ResulTus", "ResulTus.Extensions", "ResulTus.Analyzers"]
        aspnet = False
    if kind in {"trimmed", "native"}:
        fixture = AOT
        source_project = ET.parse(AOT / "ResulTus.AotSmoke.csproj")
        package_names = [PureWindowsPath(item.attrib["Include"]).stem
                         for item in source_project.findall(".//ProjectReference")]
        aspnet = False
    project = prepare(feed, work, tfm, fixture, package_names, aspnet)
    shutil.copyfile(ROOT / "global.json", work / "global.json")
    env = dict(os.environ, NUGET_PACKAGES=str(work / "packages"),
               NUGET_HTTP_CACHE_PATH=str(work / "http-cache"))
    restore = ["dotnet", "restore", project, "--configfile", work / "NuGet.Config",
               "--packages", work / "packages", "--verbosity", "normal"]
    publish_options = []
    if kind in {"trimmed", "native"}:
        restore += ["--runtime", runtime, "-p:SelfContained=true", "-p:PublishTrimmed=true"]
        publish_options = ["--runtime", runtime, "--self-contained", "true", "-p:PublishTrimmed=true"]
        if kind == "native":
            restore += ["-p:PublishAot=true"]
            publish_options += ["-p:PublishAot=true"]
    execute(restore, project.parent, diagnostics, f"{kind}-{tfm}-restore", env)
    check(feed, work, project)

    if kind in {"trimmed", "native"}:
        publish = work / "publish"
        execute(["dotnet", "publish", project, "-c", "Release", "--no-restore",
                 "-o", publish, "--verbosity", "normal", *publish_options], project.parent,
                diagnostics, f"{kind}-{tfm}-publish", env)
        check(feed, work, project)
        binary = publish / ("Consumer.exe" if runtime.startswith("win-") else "Consumer")
        execute([binary], publish, diagnostics, f"{kind}-{tfm}-run", env)
        return
    execute(["dotnet", "build", project, "-c", "Release", "--no-restore", "--verbosity", "normal"],
            project.parent, diagnostics, f"{kind}-{tfm}-build", env,
            "RESULT001" if kind == "analyzer" else None)
    if kind != "analyzer":
        execute(["dotnet", "run", "--project", project, "-c", "Release", "--no-build",
                 "--no-restore"], project.parent, diagnostics, f"{kind}-{tfm}-run", env)


def run(feed, work, diagnostics, runtime):
    names = set(feed_packages(feed))
    expected = {
        "ResulTus", "ResulTus.Extensions", "ResulTus.Collections", "ResulTus.Serialization",
        "ResulTus.AspNetCore", "ResulTus.Validation", "ResulTus.Validation.FluentValidation",
        "ResulTus.Logging", "ResulTus.Diagnostics", "ResulTus.Testing", "ResulTus.Analyzers",
        "ResulTus.SourceGenerators", "ResulTus.HttpClient", "ResulTus.Mediator",
        "ResulTus.Mediator.SourceGenerators", "ResulTus.Union", "ResulTus.Union.SourceGenerators",
        "ResulTus.Contracts", "ResulTus.Contracts.SourceGenerators", "ResulTus.Contracts.Mediator",
        "ResulTus.Resilience", "ResulTus.Resilience.DependencyInjection", "ResulTus.Workflow",
        "ResulTus.Mapper", "ResulTus.Mapper.SourceGenerators",
    }
    if names != expected:
        raise ValueError(f"Update representative coverage for changed package set: {names ^ expected}")
    diagnostics.mkdir(parents=True, exist_ok=True)
    for tfm in FRAMEWORKS:
        run_consumer(feed, work / tfm, diagnostics, tfm, "runtime", runtime)
    run_consumer(feed, work / "analyzer", diagnostics, "net10.0", "analyzer", runtime)
    for kind in ("trimmed", "native"):
        run_consumer(feed, work / kind, diagnostics, "net10.0", kind, runtime)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--feed", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--diagnostics", type=Path, required=True)
    parser.add_argument("--runtime", default="linux-x64")
    args = parser.parse_args()
    run(args.feed.resolve(), args.work.resolve(), args.diagnostics.resolve(), args.runtime)
