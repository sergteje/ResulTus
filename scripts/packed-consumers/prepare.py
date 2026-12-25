"""Create a real PackageReference consumer outside the source tree."""
import argparse
from pathlib import Path
import shutil
import xml.etree.ElementTree as ET

from pack import ROOT, feed_packages

FIXTURE = Path(__file__).resolve().parent / "Consumer"


def write_xml(xml, path):
    ET.indent(xml)
    ET.ElementTree(xml).write(path, encoding="utf-8", xml_declaration=True)


def config(feed, work):
    xml = ET.Element("configuration")
    sources = ET.SubElement(xml, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="candidate", value=str(feed))
    ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
    fallback = ET.SubElement(xml, "fallbackPackageFolders")
    ET.SubElement(fallback, "clear")
    mappings = ET.SubElement(xml, "packageSourceMapping")
    ET.SubElement(mappings, "clear")
    local = ET.SubElement(mappings, "packageSource", key="candidate")
    ET.SubElement(local, "package", pattern="ResulTus")
    ET.SubElement(local, "package", pattern="ResulTus.*")
    public = ET.SubElement(mappings, "packageSource", key="nuget.org")
    ET.SubElement(public, "package", pattern="*")
    write_xml(xml, work / "NuGet.Config")


def prepare(feed, work, tfm, fixture=FIXTURE, package_names=None, aspnet=True):
    if work == ROOT or ROOT in work.parents:
        raise ValueError("Consumer must be outside the repository to avoid its MSBuild imports")
    versions = feed_packages(feed)
    work.mkdir(parents=True, exist_ok=True)
    if any(work.iterdir()):
        raise ValueError(f"Consumer directory must be empty: {work}")
    config(feed, work)
    project = work / "Consumer"
    project.mkdir()
    for source in fixture.rglob("*.cs"):
        relative = source.relative_to(fixture)
        if {"obj", "bin"} & set(relative.parts):
            continue
        destination = project / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, destination)
    if not any(project.rglob("*.cs")):
        raise ValueError(f"No C# consumer source files: {fixture}")
    xml = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    props = ET.SubElement(xml, "PropertyGroup")
    properties = {"OutputType": "Exe", "TargetFramework": tfm, "LangVersion": "latest",
                  "ImplicitUsings": "enable", "Nullable": "enable",
                  "TreatWarningsAsErrors": "true", "EmitCompilerGeneratedFiles": "true",
                  "CompilerGeneratedFilesOutputPath": "obj/generated"}
    for key, value in properties.items():
        ET.SubElement(props, key).text = value
    items = ET.SubElement(xml, "ItemGroup")
    for name in sorted(package_names or versions):
        version = versions[name][0]
        ET.SubElement(items, "PackageReference", Include=name, Version=f"[{version}]")
    # These are external dependencies, not references to repository projects.
    external = ET.parse(ROOT / "Directory.Packages.props")
    di_version = next(item.get("Version") for item in external.findall(".//PackageVersion")
                      if item.get("Include") == "Microsoft.Extensions.DependencyInjection")
    ET.SubElement(items, "PackageReference", Include="Microsoft.Extensions.DependencyInjection",
                  Version=f"[{di_version}]")
    if aspnet:
        ET.SubElement(items, "FrameworkReference", Include="Microsoft.AspNetCore.App")
    write_xml(xml, project / "Consumer.csproj")
    return project / "Consumer.csproj"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--feed", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--tfm", default="net10.0")
    parser.add_argument("--fixture", type=Path, default=FIXTURE)
    parser.add_argument("--packages", help="Comma-separated candidate package IDs (default: all)")
    parser.add_argument("--no-aspnet", action="store_true")
    args = parser.parse_args()
    print(prepare(args.feed.resolve(), args.work.resolve(), args.tfm, args.fixture.resolve(),
                  args.packages.split(",") if args.packages else None, not args.no_aspnet))
