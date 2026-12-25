"""Assert that restore selected and installed exactly the local candidate bytes."""
import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET

from pack import feed_packages, sha512


def check(feed, work, project):
    versions = feed_packages(feed)
    xml = ET.parse(project)
    if xml.findall(".//ProjectReference"):
        raise ValueError(f"Consumer contains ProjectReference: {project}")
    direct = {item.attrib["Include"] for item in xml.findall(".//PackageReference")
              if item.attrib["Include"] in versions}
    if not direct:
        raise ValueError("Consumer contains no candidate package references")
    assets = json.loads((project.parent / "obj/project.assets.json").read_text())
    cache = work / "packages"
    actual = {Path(path).resolve() for path in assets["packageFolders"]}
    if actual != {cache.resolve()}:
        raise ValueError(f"Restore was not isolated to {cache}: {actual}")
    resolved = set()
    for key, library in assets["libraries"].items():
        name, version = key.rsplit("/", 1)
        if name != "ResulTus" and not name.startswith("ResulTus."):
            continue
        if name not in versions or library["type"] != "package":
            raise ValueError(f"Unexpected candidate library: {key}")
        expected, candidate = versions[name]
        if version != expected:
            raise ValueError(f"Restore selected {key}, expected {name}/{expected}")
        installed = cache / library["path"] / f"{name.lower()}.{version.lower()}.nupkg"
        if not installed.is_file() or sha512(installed) != sha512(candidate):
            raise ValueError(f"Restored package is not the local feed bytes: {key}")
        resolved.add(name)
    if not direct <= resolved:
        raise ValueError(f"Restore omitted direct package references: {direct - resolved}")
    print(f"Verified {len(resolved)} local candidate package(s), exact resolved versions and SHA512")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--feed", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--project", type=Path, required=True)
    args = parser.parse_args()
    check(args.feed.resolve(), args.work.resolve(), args.project.resolve())
