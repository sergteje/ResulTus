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


def package_metadata(path):
    with zipfile.ZipFile(path) as archive:
        manifest = next(n for n in archive.namelist() if n.endswith(".nuspec"))
        xml = ET.fromstring(archive.read(manifest))
    metadata = xml.find("{*}metadata")
    return metadata.findtext("{*}id"), metadata.findtext("{*}version")


def feed_packages(feed):
    packages = {}
    for path in sorted(feed.glob("*.nupkg")):
        name, version = package_metadata(path)
        if name in packages:
            raise ValueError(f"Duplicate package in feed: {name}")
        packages[name] = (version, path)
    source = {name: version for name, (version, _) in packages_from_source().items()}
    actual = {name: version for name, (version, _) in packages.items()}
    if source != actual:
        raise ValueError(f"Feed does not match the candidate package set: expected {source}, got {actual}")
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
