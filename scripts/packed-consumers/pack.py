"""Build the isolated feed from the exact source-package versions (SDK 11, Release build required)."""
import argparse
import hashlib
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[2]


def packages_from_source():
    projects = {}
    for path in sorted((ROOT / "src").glob("*/*.csproj")):
        xml = ET.parse(path)
        name = xml.findtext(".//PackageId") or path.stem
        version = xml.findtext(".//Version")
        if not version or name in projects:
            raise ValueError(f"Missing version or duplicate package: {path}")
        projects[name] = (version, path)
    return projects


def package_manifest(path):
    with zipfile.ZipFile(path) as archive:
        manifest = next(n for n in archive.namelist() if n.endswith(".nuspec"))
        xml = ET.fromstring(archive.read(manifest))
    return xml.find("{*}metadata")


def package_metadata(path):
    metadata = package_manifest(path)
    return metadata.findtext("{*}id"), metadata.findtext("{*}version")


def framework_name(value):
    return value.lower().replace(".netcoreapp,version=v", "net").replace(".netcoreapp", "net")


def validate_dependencies(project, package, projects):
    """Check all ordinary project/package dependency edges, not just the omnibus restore.

    Current production references are unconditional. Fail closed if a conditional reference is
    added so its actual MSBuild condition must be handled explicitly rather than guessed.
    """
    xml = ET.parse(project)
    tfms = (xml.findtext(".//TargetFrameworks") or xml.findtext(".//TargetFramework")).split(";")
    expected = set()
    private = set()
    project_ids = {path.resolve(): name for name, (_, path) in projects.items()}
    suppress = (xml.findtext(".//SuppressDependenciesWhenPacking") or "").lower() == "true"
    for group in xml.findall(".//ItemGroup"):
        for ref in list(group.findall("ProjectReference")) + list(group.findall("PackageReference")):
            if group.get("Condition") or ref.get("Condition"):
                raise ValueError(f"Update dependency validation for conditional reference in {project}: {ref.attrib}")
            value = ref.attrib["Include"]
            hidden = (ref.get("PrivateAssets") or ref.findtext("PrivateAssets") or "").lower() == "all"
            no_output = (ref.get("ReferenceOutputAssembly") or
                         ref.findtext("ReferenceOutputAssembly") or "").lower() == "false"
            if ref.tag == "ProjectReference":
                target = (project.parent / value.replace("\\", "/")).resolve()
                if target not in project_ids:
                    if hidden or no_output:
                        continue
                    raise ValueError(f"Production ProjectReference is not a candidate package: {value}")
                value = project_ids[target]
            if hidden or no_output or suppress:
                private.add(value.lower())
            else:
                expected.add(value.lower())

    metadata = package_manifest(package)
    dependencies = metadata.find("{*}dependencies")
    groups = {} if dependencies is None else {
        framework_name(group.get("targetFramework", "")):
            {dep.attrib["id"].lower() for dep in group.findall("{*}dependency")}
        for group in dependencies.findall("{*}group")
    }
    ungrouped = set() if dependencies is None else {
        dep.attrib["id"].lower() for dep in dependencies.findall("{*}dependency")
    }
    leaked = private & (ungrouped | set().union(*groups.values())) - expected
    if leaked:
        raise ValueError(f"{package.name}: private dependencies leaked into nuspec: {sorted(leaked)}")
    for tfm in tfms:
        actual = groups.get(framework_name(tfm), set()) if groups else ungrouped
        missing = expected - actual
        if missing:
            raise ValueError(f"{package.name} ({tfm}): missing nuspec dependencies {sorted(missing)}")


def feed_packages(feed):
    packages = {}
    for path in sorted(feed.glob("*.nupkg")):
        name, version = package_metadata(path)
        if name in packages:
            raise ValueError(f"Duplicate package in feed: {name}")
        packages[name] = (version, path)
    projects = packages_from_source()
    source = {name: version for name, (version, _) in projects.items()}
    actual = {name: version for name, (version, _) in packages.items()}
    if source != actual:
        raise ValueError(f"Feed does not match the candidate package set: expected {source}, got {actual}")
    for name, (_, package) in packages.items():
        validate_dependencies(projects[name][1], package, projects)
    return packages


def sha512(path):
    return hashlib.sha512(path.read_bytes()).hexdigest()


def pack(feed):
    feed.mkdir(parents=True, exist_ok=True)
    if any(feed.iterdir()):
        raise ValueError(f"Feed must be empty: {feed}")
    projects = packages_from_source()
    for _, project in projects.values():
        subprocess.run(["dotnet", "pack", str(project), "-c", "Release", "--no-build",
                        "--no-restore", "-o", str(feed), "--verbosity", "normal"],
                       cwd=ROOT, check=True)
    for name, (version, path) in feed_packages(feed).items():
        print(f"{name} {version}: SHA512 {sha512(path)}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--feed", type=Path, required=True)
    args = parser.parse_args()
    pack(args.feed.resolve())
