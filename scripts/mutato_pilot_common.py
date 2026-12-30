"""Shared fixed-lane Mutato proof implementation. Entrypoints bind immutable reviewed lane manifests."""
from dataclasses import dataclass, replace
import base64
import collections
import gzip
import hashlib
import json
import pathlib
import re
import shutil
import subprocess
import sys
import stat
import urllib.request
import zipfile
import xml.etree.ElementTree as ET

def check(condition, message):
    if not condition:
        raise SystemExit(message)
def git(*args):
    return subprocess.check_output(["git", "-C", str(REPO), *args])
def blob(path):
    return git("hash-object", str(path)).decode().strip()
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def get(url):
    check(url.startswith("https://api.nuget.org/"), "Unapproved metadata endpoint")
    req = urllib.request.Request(url, headers={"Cache-Control": "no-cache", "Pragma": "no-cache"})
    with urllib.request.urlopen(req, timeout=60) as response:
        check(response.geturl().startswith("https://api.nuget.org/"), "Unapproved metadata redirect")
        b = response.read()
    return gzip.decompress(b) if b[:2] == b"\x1f\x8b" else b
def version_key(s):
    a, sep, pre = s.strip().lower().split("+")[0].partition("-")
    n = tuple(int(x) for x in a.split("."))
    return (n + (0,) * (4-len(n)), 1 if not sep else 0,
            tuple((0, int(x)) if x.isdigit() else (1, x) for x in pre.split(".")) if sep else ())
def in_range(r, v):
    r = r.strip()
    x = version_key(v)
    if r[0] not in "[(": return x >= version_key(r)
    if "," not in r: return x == version_key(r[1:-1])
    lo, hi = (s.strip() for s in r[1:-1].split(",", 1))
    return (not lo or (x >= version_key(lo) if r[0] == "[" else x > version_key(lo))) and (not hi or (x <= version_key(hi) if r[-1] == "]" else x < version_key(hi)))
def check_folders(ap, a, record=False):
    # NuGet may serialize the exact container path with or without a terminal slash.
    # No other spelling, fallback directory, or second path is acceptable.
    folder_map=a.get("packageFolders",{})
    check(isinstance(folder_map,dict),"Malformed packageFolders")
    folders=list(folder_map)
    restore=a.get("project",{}).get("restore",{})
    packages_path=restore.get("packagesPath")
    fallbacks=restore.get("fallbackFolders",[])
    info={"projectAssets":str(ap.relative_to(REPO)),"packageFolderKeys":folders,
          "packagesPathMatches":"packagesPath" not in restore or packages_path in ("/packages","/packages/"),
          "fallbackFoldersEmpty":"fallbackFolders" not in restore or fallbacks in ([],{})}
    if record:
        path=HOST_EVIDENCE/"package-folders.json"
        records=json.loads(path.read_text()) if path.exists() else []
        records.append(info)
        path.write_text(json.dumps(records,indent=2))
    print("Package folder check:",json.dumps(info),flush=True)
    check(folders in [["/packages"],["/packages/"]],"Unexpected package folder; no external fallback allowed")
    check(info["packagesPathMatches"],"Unexpected restore packagesPath")
    check(info["fallbackFoldersEmpty"],"Unexpected restore fallbackFolders")
def download_declarations(a):
    # NuGet PackageDownload is recorded only under project.frameworks, not libraries.
    # Require exact closed versions (NuGet can serialize a single exact version as [v] or [v,v]).
    # No floating/ranged/ambiguous dependency may authorize an extra package.
    # https://github.com/NuGet/NuGet.Client/blob/dev/src/NuGet.Core/NuGet.ProjectModel/PackageSpecWriter.cs
    result=[]
    for framework, spec in a.get("project",{}).get("frameworks",{}).items():
        deps=spec.get("downloadDependencies",[])
        check(isinstance(deps,list),"Malformed SDK downloadDependencies")
        for dep in deps:
            name=dep["name"].lower()
            check(re.fullmatch(r"[a-z0-9._-]+",name) is not None,"Malformed SDK download identity")
            for r in dep["version"].split(";"):
                exact=re.fullmatch(r"\[([^,\]]+)(?:,\s*([^\]]+))?\]",r.strip())
                check(exact is not None,"Non-exact SDK downloadDependencies version")
                v=exact.group(1).strip().lower()
                check(re.fullmatch(r"[a-z0-9.+-]+",v) is not None,"Malformed SDK download version")
                check(exact.group(2) is None or exact.group(2).strip().lower()==v,"Non-exact SDK downloadDependencies range")
                result.append({"framework":framework,"name":name,"version":v,"declared":r})
    return sorted(result,key=lambda d:(d["framework"],d["name"],d["version"],d["declared"]))
def actual_graph():
    assets={}
    paths=list(REPO.rglob("project.assets.json"))
    check(paths, "No actual restore assets")
    for ap in paths:
        a=json.loads(ap.read_text())
        check_folders(ap,a)
        check(all(typ["type"] in {"package","project"} for typ in a["libraries"].values()),"Unexpected assets identity type")
        assets[str(ap.relative_to(REPO))]={"libraries":{identity.lower():typ.get("sha512","") for identity,typ in a["libraries"].items() if typ["type"]=="package"},"downloadDependencies":download_declarations(a)}
    return assets
def inventory(path):
    result={}
    for p in sorted(path.rglob("*")):
        check(not p.is_symlink(),"Unexpected symlink in audited package inputs")
        if p.is_file(): result[str(p.relative_to(path))]=sha(p)
    return result
def compare_inputs():
    saved=json.loads((HOST_EVIDENCE/"frozen-inputs.json").read_text())
    check(actual_graph()==saved["graph"],"Actual restored package graph changed")
    for name,p in [("packages",PKGS),("feed",FEED),("tool",TOOL_DIR)]:
        check(inventory(p)==saved[name],"Audited input content changed: "+name)
    print("Audited package graph and read-only input inventories unchanged")
def regular(path, root):
    rel=path.relative_to(root)
    check(not root.is_symlink() and all(not (root.joinpath(*rel.parts[:i])).is_symlink() for i in range(1,len(rel.parts)+1)), "Evidence is a symlink")
    check(stat.S_ISREG(path.lstat().st_mode),"Evidence is not a regular file")
    check(path.stat().st_nlink==1,"Unexpected linked evidence file")
    return path


# Closed reviewed lanes. No workflow/CLI lane selector, file glob, or test filter is accepted.
@dataclass(frozen=True)
class LaneSpec:
    reviewed_inputs: str
    target: str
    test: str
    source_file: str
    test_file: str
    source_blobs: tuple[tuple[str, str], ...]
    test_blob: str
    test_csproj_blob: str
    test_support_blobs: tuple[tuple[str, str], ...]
    test_class: str
    selected: tuple[str, ...]
    excluded: tuple[str, ...]
    test_regex: str
    reviewed_subtrees: tuple[tuple[str, str], ...]
    restore_extra: tuple[str, ...]
    clone_only: tuple[str, ...]
    test_compile_block: str
    extra_removals: tuple[str, ...]
    expected_test_compile: tuple[str, ...]
    scope_mode: str
    clone_description: str
    property: tuple[str, int] | None
    prior_artifact_key: str
    prior_artifact_hash: str
    audit_count: int
    public_baseline: tuple[str, int, str, str, str] | None
    witness_original: str
    witness_replacements: tuple[str, ...]
    witness_line: int | None
    witness_category: str | None

COMMON_RESTORE = (
    "coverlet.collector/10.1.1",
    "coverlet.msbuild/10.1.1",
    "cscheck/4.9.1",
    "microsoft.applicationinsights/2.23.0",
    "microsoft.bcl.asyncinterfaces/6.0.0",
    "microsoft.codecoverage/18.13.0",
    "microsoft.net.illink.tasks/10.0.16",
    "microsoft.net.test.sdk/18.13.0",
    "microsoft.testing.extensions.telemetry/2.5.3",
    "microsoft.testing.extensions.trxreport.abstractions/2.5.3",
    "microsoft.testing.platform/2.5.3",
    "microsoft.testing.platform.msbuild/2.5.3",
    "microsoft.testplatform.objectmodel/18.13.0",
    "microsoft.testplatform.testhost/18.13.0",
    "microsoft.win32.registry/5.0.0",
    "resultus/1.9.0",
    "system.security.accesscontrol/6.0.1",
    "xunit.analyzers/2.4.0",
    "xunit.runner.visualstudio/4.0.2",
    "xunit.v3/4.0.4",
    "xunit.v3.assert/4.0.4",
    "xunit.v3.common/4.0.4",
    "xunit.v3.core.mtp-v2/4.0.4",
    "xunit.v3.extensibility.core/4.0.4",
    "xunit.v3.mtp-v2/4.0.4",
    "xunit.v3.runner.common/4.0.4",
    "xunit.v3.runner.inproc.console/4.0.4",
)
COLLECTIONS = LaneSpec(
    reviewed_inputs="c199529ff764784427aaa5a5fd393bd275e9432c",
    target="src/ResulTus.Collections/ResulTus.Collections.csproj",
    test="tests/ResulTus.Collections.Tests/ResulTus.Collections.Tests.csproj",
    source_file="src/ResulTus.Collections/TraversalReport.cs",
    test_file="tests/ResulTus.Collections.Tests/TraversalReportTests.cs",
    source_blobs=(
        ("src/ResulTus.Collections/ResultCollectionAsyncExtensions.cs", "18da420411aefd0ec040d62bb4f980c9d7e8cc73"),
        ("src/ResulTus.Collections/ResultCollectionExtensions.cs", "8fbeadbb88e8f2912c1776cbf7c3bb7a87f83b7c"),
        ("src/ResulTus.Collections/ResultTraversalExtensions.cs", "6770aa2858954fd010667b4992394b8dae84cbe0"),
        ("src/ResulTus.Collections/TraversalReport.cs", "fbf0ea30c391d3eac95e7e777f61be2b87d12d2f"),
        ("src/ResulTus.Collections/TypedResultCollectionExtensions.cs", "5fd99df181d70d2888bb9b73015f52b9bb7e4cf0"),
        ("src/ResulTus.Collections/UnitResultCollectionExtensions.cs", "76772a28515888c3bfac5c1eb00574b506f0c865"),
    ),
    test_blob="953ac19f12d36446512e7d3ec9f17173b94f5deb",
    test_csproj_blob="b96f043d80deed500d5ae5095286e4933ba57b62",
    test_support_blobs=(("tests/ResulTus.Collections.Tests/Usings.cs", "cce20325422a488b4ca36ee27849c4ea6cbfd4be"), ("tests/Shared/AllocationProbe.cs", "ed7e247d4fe97f4ce240fe5e7cb5d458f9f23980"), ("tests/Shared/PropertyChecks.cs", "11b114ee1494bdc14a2169190adfade35f048b3c")),
    test_class="ResulTus.Collections.Tests.TraversalReportTests.",
    selected=("TraverseAll_MixedSinglePass_PreservesIndicesAndNullErrors", "TraverseAll_EmptyAndAllFailures_DistinguishCounts"),
    excluded=(
        "TraverseAll_ValueTier_PreservesError",
        "TraverseAll_SelectorThrows_DisposesAndPropagates",
        "TraverseAllAsync_Mixed_PreservesOrder",
        "TraverseAllAsync_ValueTier_PreservesFailure",
        "TraverseAllAsync_CancellationAfterSelector_StopsAndDisposes",
        "TraverseAllAsync_PreCancelled_DoesNotEnumerate",
        "TraverseAll_NullArguments_Throws",
        "TraverseAllAsync_NullArguments_Throws",
        "TraverseAllAsync_CancellationDuringFinalMove_Propagates",
        "TraverseAll_ValueTier_DefaultAndNullSuccess_Preserved",
        "TraverseAllAsync_SelectorFaults_Disposes",
        "TraverseAllAsync_ForwardsToken",
    ),
    test_regex="public (?:async Task|void) (TraverseAll\\w+)\\(",
    reviewed_subtrees=(
        ("src/ResulTus", "6bb9aad5d386d9877dd6d48e6f2b8e40c97cb4b9"),
        ("src/ResulTus.Collections", "1d27702628ba38560a1776814e99f38d9a20c249"),
        ("src/ResulTus.Extensions", "ff96b96fcdf0304e1cd683fea0b186d4f4f94e30"),
        ("tests/ResulTus.Collections.Tests", "12519daeebb693a4336382b94ebc0a1e8b39f033"),
        ("tests/Shared", "790ee4076d65b483778af72c272801ce942aa4f0"),
    ),
    restore_extra=("resultus.collections/1.11.0", "resultus.extensions/1.10.0"),
    clone_only=(
        "src/ResulTus/ResulTus.csproj",
        "src/ResulTus.Collections/ResulTus.Collections.csproj",
        "src/ResulTus.Extensions/ResulTus.Extensions.csproj",
        "tests/ResulTus.Collections.Tests/ResulTus.Collections.Tests.csproj",
    ),
    test_compile_block="  <ItemGroup><Compile Include=\"TraversalReportTests.cs\" /><Using Include=\"Xunit\" /><Using Include=\"ResulTus\" /><Using Include=\"ResulTus.Collections\" /></ItemGroup>\n</Project>",
    extra_removals=(),
    expected_test_compile=(),
    scope_mode="fresh-one-file-two-test-pilot",
    clone_description="FluentAssertions unused in exact isolated test subset; original repository dependency and Usings.cs remain unchanged",
    property=None,
    prior_artifact_key="historicalStage1ArtifactSha256",
    prior_artifact_hash="a4ed02ed9e19b4f578c47c9024c0317640d749a202bd7e08420e12b9434e6019",
    audit_count=56,
    public_baseline=None,
    witness_original="ProcessedCount - SuccessCount",
    witness_replacements=("ProcessedCount + SuccessCount",),
    witness_line=None,
    witness_category=None,
)
UNION = LaneSpec(
    reviewed_inputs="edcf85a30b3da8c32858f5c285ea98cf1f3cfe9b",
    target="src/ResulTus.Union/ResulTus.Union.csproj",
    test="tests/ResulTus.Union.Tests/ResulTus.Union.Tests.csproj",
    source_file="src/ResulTus.Union/Union.cs",
    test_file="tests/ResulTus.Union.Tests/PropertyTests.cs",
    source_blobs=(
        ("src/ResulTus.Union/Either.cs", "78897d1b3b66debc39b1ddcf0e68fba5278ce26f"),
        ("src/ResulTus.Union/Option.cs", "d4d4cc4b440c61f85419e5577c958b76cb783cea"),
        ("src/ResulTus.Union/OptionEitherExtensions.cs", "14ac0b28374a93790df668142f96b91ecb976b81"),
        ("src/ResulTus.Union/Serialization/EitherJsonConverter.cs", "92030da53ba8d2546189adfece888e51d8ae653e"),
        ("src/ResulTus.Union/Serialization/JsonPayloadConverter.cs", "ea0b6d4c5782d03751718819c9ddf69d3a64f08e"),
        ("src/ResulTus.Union/Serialization/OptionJsonConverter.cs", "e566a441552ac2ec9355a7d008b218777d20c6c6"),
        ("src/ResulTus.Union/Serialization/UnionJsonConverter.cs", "8466871665c3374a637e07547aea91003b9431b6"),
        ("src/ResulTus.Union/Serialization/UnionJsonConverterFactory.cs", "ce39db38793c83791a1bf4c09beea595e0a49df3"),
        ("src/ResulTus.Union/Serialization/UnionJsonReadOptions.cs", "a4f6c5f7e8b989916f6023d51ee0e3979e4a7c71"),
        ("src/ResulTus.Union/Serialization/UnionJsonSerializerOptionsExtensions.cs", "d488c78782a64ee5f3161ea81005225a8397e317"),
        ("src/ResulTus.Union/Union.cs", "4bc31b6e11eb39fc423c9b6f5b1f0844d9fa6934"),
        ("src/ResulTus.Union/UnionAttribute.cs", "9d1aaa0a1b53cfc47e01510e81ee24a01a8ff9b5"),
        ("src/ResulTus.Union/UnionResultExtensions.cs", "f12ff336aad998461517f7e8892f635276df1a8e"),
    ),
    test_blob="1675486a586aeed5de4046d974a9e01496e38c0f",
    test_csproj_blob="690d8e7acbb833fbff55ca15417a76f593be38fb",
    test_support_blobs=(("tests/ResulTus.Union.Tests/Usings.cs", "88374c8cc31f52dc456f2b28409a815ccd7d5189"), ("tests/Shared/PropertyChecks.cs", "11b114ee1494bdc14a2169190adfade35f048b3c")),
    test_class="ResulTus.Union.Tests.PropertyTests.",
    selected=("EitherAndUnion_PreserveActiveCase", "Union_AccessorsAndMatch_PreserveActiveCase", "Union_MapFirstAndSecond_PreserveOtherAlternative"),
    excluded=("Option_PreservesActiveCase", "Either_AccessorsAndMatch_PreserveActiveCase", "Either_MapAndBind_PreserveOtherAlternative", "Option_AccessorsAndFallbacks_PreserveActiveCase", "Option_BindFilterAndAlternatives_PreserveActiveCase"),
    test_regex="public void (\\w+)\\(",
    reviewed_subtrees=(
        ("src/ResulTus", "6bb9aad5d386d9877dd6d48e6f2b8e40c97cb4b9"),
        ("src/ResulTus.Union", "c97ef253f5bbfe6daa76050e7f4331f6c364d8a4"),
        ("tests/ResulTus.Union.Tests", "9df7108ecc331b0ca6f6d6e81bab59f440ecd63b"),
        ("tests/Shared", "790ee4076d65b483778af72c272801ce942aa4f0"),
    ),
    restore_extra=("resultus.union/0.3.0",),
    clone_only=("src/ResulTus/ResulTus.csproj", "src/ResulTus.Union/ResulTus.Union.csproj", "tests/ResulTus.Union.Tests/ResulTus.Union.Tests.csproj"),
    test_compile_block="  <ItemGroup><Compile Include=\"PropertyTests.cs\" /><Using Include=\"Xunit\" /><Using Include=\"ResulTus\" /><Using Include=\"ResulTus.Union\" /></ItemGroup>\n</Project>",
    extra_removals=(
        "    <ProjectReference Include=\"..\\..\\src\\ResulTus.Serialization\\ResulTus.Serialization.csproj\" />\n",
        "    <ProjectReference Include=\"..\\..\\src\\ResulTus.Union.SourceGenerators\\ResulTus.Union.SourceGenerators.csproj\" />\n",
        "    <!-- Not PrivateAssets here: the harness builds CSharpCompilation and runs the generator directly. -->\n",
        "    <PackageReference Include=\"Microsoft.CodeAnalysis.CSharp\" />\n",
    ),
    expected_test_compile=("/work/repo/tests/ResulTus.Union.Tests/PropertyTests.cs", "/work/repo/tests/Shared/PropertyChecks.cs"),
    scope_mode="fresh-one-file-three-test-pilot",
    clone_description="FluentAssertions, compiler API, Serialization and Union.SourceGenerators references unused in exact isolated subset; original repository metadata and Usings.cs remain unchanged",
    property=("0N0XIzNsQ0O2", 256),
    prior_artifact_key="priorCollectionsArtifactSha256",
    prior_artifact_hash="5e4a8bf6848a86b830a9cc39b4237021ae921fddb5247c28d2eb1fd4c36a9db8",
    audit_count=55,
    public_baseline=(
        "resultus.union/0.3.0",
        274810,
        "ac3aaefa40490396181c972f1859e53b2992aa5ec8a0703c9fb7b8f94a69cb75",
        "MIT",
        "011ca31faf82ce8ade24f8e4e922132b4fc72c9c",
    ),
    witness_original="_isSecond",
    witness_replacements=("true", "false"),
    witness_line=111,
    witness_category="ForcedConditional",
)
# Independently reviewed nominal Either value pilot. Fixed clone and exactly three nominal Facts.
EITHER = replace(
    UNION,
    reviewed_inputs="edcf85a30b3da8c32858f5c285ea98cf1f3cfe9b",
    source_file="src/ResulTus.Union/Either.cs",
    selected=("EitherAndUnion_PreserveActiveCase", "Either_AccessorsAndMatch_PreserveActiveCase", "Either_MapAndBind_PreserveOtherAlternative"),
    excluded=("Option_PreservesActiveCase", "Union_AccessorsAndMatch_PreserveActiveCase", "Union_MapFirstAndSecond_PreserveOtherAlternative", "Option_AccessorsAndFallbacks_PreserveActiveCase", "Option_BindFilterAndAlternatives_PreserveActiveCase"),
    scope_mode="fresh-one-file-three-test-pilot",
    prior_artifact_key="priorEitherOneTestArtifactSha256",
    prior_artifact_hash="0e2564e6f55d98c73f332891bf92cc12f910fdc96123a63e5b909ff56de769ff",
    witness_original="_isRight",
    witness_line=122,
)
# Independently reviewed Option value pilot, with exactly three nominal Facts.
OPTION = replace(
    UNION,
    reviewed_inputs="edcf85a30b3da8c32858f5c285ea98cf1f3cfe9b",
    source_file="src/ResulTus.Union/Option.cs",
    selected=("Option_PreservesActiveCase", "Option_AccessorsAndFallbacks_PreserveActiveCase", "Option_BindFilterAndAlternatives_PreserveActiveCase"),
    excluded=("EitherAndUnion_PreserveActiveCase", "Union_AccessorsAndMatch_PreserveActiveCase", "Union_MapFirstAndSecond_PreserveOtherAlternative", "Either_AccessorsAndMatch_PreserveActiveCase", "Either_MapAndBind_PreserveOtherAlternative"),
    scope_mode="fresh-one-file-three-test-pilot",
    prior_artifact_key="priorOptionOneTestArtifactSha256",
    prior_artifact_hash="5b07200c0f89b8d35f2255f42b276f05d1e153c30c35d51528c07b89fb64e4ca",
    witness_original="_isSome",
    witness_line=47,
)
TOOL_VERSION = "0.9.15"
TOOL_COMMIT = "159c39341e87b199a1151f1827148071c9d9e14d"
TOOL_ARCHIVES = {"mutato": (29790,"11bd35b765769caa701aa5afff041591030d22e54ceb3d4c39d0277dd8d53781"),
    "mutato.linux-x64": (43194549,"030c29afbc4984998c3b487225ffad228b802f42292882066f8346aa44611a91")}
TOOL_ROOT = "tools/net10.0/linux-x64"
EMBEDDED = dict(item.rsplit("/",1) for item in """fsharp.compiler.service/43.14.102 fsharp.core/11.0.102 gitreader.core/1.20.0 gitreader/1.20.0 google.protobuf/3.37.1 microsoft.codeanalysis.csharp/5.13.0 microsoft.codeanalysis.common/5.13.0 system.commandline.staticcompletions/3.0.1 system.commandline/3.0.1 wcwidth/4.0.1 xenoatom.ansi/1.7.1 xenoatom.msbuildpipelogger/2.0.3 xenoatom.terminal.ui/3.13.0 xenoatom.terminal/2.7.0""".split())
SOURCE_REFS = {tuple(x.rsplit("/",1)) for x in """microsoft.codeanalysis.bannedapianalyzers/5.6.0 grpc.tools/2.86.0 microsoft.testing.platform.servermode.client.sources/2.5.3 microsoft.testing.platform/2.3.1 microsoft.testing.extensions.trxreport.abstractions/2.3.1 microsoft.testplatform.objectmodel/17.0.0 xunit.abstractions/2.0.3 xunit.v3.extensibility.core/3.0.0 xunit.v3.extensibility.core/4.0.0 xunit.v3.runner.common/3.0.0 xunit.v3.runner.common/4.0.0""".split()}
# Reviewed subtrees and parent-level build inputs are pinned rather than auto-discovered.
REVIEWED_BUILD_INPUTS = {
    ".editorconfig": "ba6330070bbcac268067c7ce6a32cf2c4ef1b2c4",
    ".gitattributes": "0c4a7095d6a13a0945775888cf6582a3f8e84e85",
    ".gitignore": "97834757cefbb4487362a51319c5d3034197eaae",
    "Directory.Build.props": "1eaace60cb6356274047801cc2df73571a871a9a",
    "Directory.Build.targets": "d5ab75a53b6ec61850e5099f027c0cb31ac48106",
    "Directory.Packages.props": "4e764c535e4ea9f02f039254c001a6955131cfd4",
    "global.json": "568ee5c91401cfc126595155c98277b177329594",
    "assets/branding/icon.png": "e3ad11f5b44e0c221bec29207c28bd3c0d084b23"
}
def save(name, value):
    (HOST_EVIDENCE/name).write_text(json.dumps(value,indent=2,sort_keys=True)+"\n", encoding="utf-8")
def verify_source():
    check(re.fullmatch(r"[0-9a-f]{40}",SOURCE) is not None,"Invalid trusted main SHA")
    check(git("rev-parse","HEAD").decode().strip()==SOURCE,"Wrong main snapshot")
    for path, digest in REVIEWED_SUBTREES.items():
        check(git("rev-parse","HEAD:"+path).decode().strip()==digest,"Reviewed input subtree changed; re-review required: "+path)
    for path, digest in REVIEWED_BUILD_INPUTS.items():
        check(blob(REPO/path)==digest,"Reviewed build input changed; re-review required: "+path)
    # No new ancestor build/config file may affect any of the pinned project trees.
    ancestors={".","src","tests"}
    control_names={".editorconfig",".globalconfig","global.json","nuget.config","msbuild.rsp","directory.build.rsp"}
    observed=set()
    for path in git("ls-files","-z").decode().split("\0"):
        if not path:
            continue
        p=pathlib.PurePosixPath(path)
        name=p.name.lower()
        if str(p.parent) in ancestors and (name in control_names or (name.startswith("directory.") and name.endswith((".props",".targets")))):
            observed.add(path)
    expected={p for p in REVIEWED_BUILD_INPUTS if pathlib.PurePosixPath(p).name.lower() in control_names or pathlib.PurePosixPath(p).name.lower().startswith("directory.")}
    check(observed==expected,"New or missing ancestor build/config input; re-review required")
    check(not git("remote").strip(),"Unexpected remote")
    for path, digest in {**SOURCE_BLOBS, **TEST_SUPPORT_BLOBS, TEST_FILE:TEST_BLOB}.items():
        check(blob(REPO/path)==digest,"Source/test file differs: "+path)
def prepare():
    verify_source()
    check(not git("status","--porcelain","--untracked-files=all").strip(),"Unexpected initial clone changes")
    check(blob(REPO/TEST)==TEST_CSPROJ_BLOB,"Original test project metadata differs")
    test=(REPO/TEST_FILE).read_text()
    actual=re.findall(LANE.test_regex,test)
    check(len(actual)==len(SELECTED+EXCLUDED) and set(CLASS+x for x in actual)==set(SELECTED+EXCLUDED),"Test manifest differs")
    for path in CLONE_ONLY:
        p=REPO/path
        s=p.read_text()
        old="<TargetFrameworks>net8.0;net9.0;net10.0;net11.0</TargetFrameworks>"
        check(s.count(old)==1,"Unexpected frameworks: "+path)
        s=s.replace(old,"<TargetFramework>net10.0</TargetFramework>")
        if path==TEST:
            ref='<PackageReference Include="xunit.v3.mtp-off" />'
            check(s.count(ref)==1 and s.count("<IsTestProject>true</IsTestProject>")==1,"Unexpected test project")
            s=s.replace(ref,'<PackageReference Include="xunit.v3" VersionOverride="4.0.4" />')
            s=s.replace("<IsTestProject>true</IsTestProject>","<IsTestProject>true</IsTestProject>\n    <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>\n    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>")
            # The selected test class and linked helpers do not reference FluentAssertions.
            # Keep original source files unchanged, omit the global-usings file only from this clone,
            # and supply its three used namespaces through MSBuild Using items.
            fa='    <PackageReference Include="FluentAssertions" />\n'
            check(s.count(fa)==1,"Unexpected FluentAssertions project reference")
            s=s.replace(fa,"")
            # Additional references are removed only if the fixed reviewed lane proves them unused.
            for entry in LANE.extra_removals:
                check(s.count(entry)==1,"Unexpected unused project/package metadata")
                s=s.replace(entry,"")
            s=s.replace("</Project>",LANE.test_compile_block)
        p.write_text(s)
    check(set(git("diff","--name-only").decode().splitlines())==set(CLONE_ONLY),"Unexpected clone patch")
    (HOST_EVIDENCE/"clone-only.patch").write_bytes(git("diff","HEAD","--binary"))
    check(not CONFIG_PATH.parent.exists(),"Existing Mutato config/history")
    CONFIG_PATH.parent.mkdir()
    cfg={"projects":["/work/repo/"+TARGET], "test-projects":["/work/repo/"+TEST],
        "files":["/work/repo/"+SOURCE_FILE],
        "exclude-files":["/work/repo/"+p for p in SOURCE_BLOBS if p!=SOURCE_FILE],
        "test-classes":[CLASS[:-1]], "exclude-tests":EXCLUDED, "host":"xunit",
        "target-framework":"net10.0","configuration":"Release","workers":1}
    save("scope-config.json",cfg)
    CONFIG_PATH.write_bytes((HOST_EVIDENCE/"scope-config.json").read_bytes())
    scope={"source":SOURCE,"sourceBlobs":SOURCE_BLOBS,"selected":SELECTED,"excluded":EXCLUDED,"allowedFile":SOURCE_FILE,"mode":LANE.scope_mode,"originalTestProjectBlob":TEST_CSPROJ_BLOB,"unchangedTestSupportBlobs":TEST_SUPPORT_BLOBS,"cloneOnlyDependencyRemoval":LANE.clone_description}
    if LANE.property is not None:
        scope["deterministicProperty"]={"seed":LANE.property[0],"iterations":LANE.property[1]}
    save("scope-manifest.json",scope)
    for name,url in [("online","https://api.nuget.org/v3/index.json"),("offline","/feed")]:
        (ROOT/(name+".config")).write_text(f'<configuration><packageSources><clear/><add key="{name}" value="{url}"/></packageSources><fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>')
    (HOST_EVIDENCE/"offline.config").write_bytes((ROOT/"offline.config").read_bytes())
    (ROOT/"selected-tests.txt").write_text("\n".join(SELECTED)+"\n")
    save("identity.json",{"source":SOURCE,"tree":git("rev-parse","HEAD^{tree}").decode().strip(),"reviewedInputs":REVIEWED_INPUTS,"reviewedSubtrees":REVIEWED_SUBTREES,"reviewedBuildInputs":REVIEWED_BUILD_INPUTS,"toolCommit":TOOL_COMMIT,"toolVersion":TOOL_VERSION})
def archive_bytes(name,ver):
    check(re.fullmatch(r"[a-z0-9._-]+",name) is not None and re.fullmatch(r"[a-z0-9.+-]+",ver) is not None,"Malformed package identity")
    return get(f"https://api.nuget.org/v3-flatcontainer/{name}/{ver}/{name}.{ver}.nupkg")
def meta(data,name,ver):
    import io
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        check(z.testzip() is None,"Archive CRC failure "+name)
        nuspecs=[x for x in z.namelist() if x.endswith(".nuspec") and "/" not in x]
        check(len(nuspecs)==1,"Missing or ambiguous nuspec "+name)
        md=ET.fromstring(z.read(nuspecs[0])).find("{*}metadata")
        check(md is not None and md.findtext("{*}id","").lower()==name and md.findtext("{*}version","").lower()==ver,"Nuspec id/version mismatch "+name)
        lic=md.find("{*}license")
        info={"sha256":hashlib.sha256(data).hexdigest(),"licenseType":lic.get("type") if lic is not None else None,"license":lic.text if lic is not None else None,"licenseUrl":md.findtext("{*}licenseUrl")}
        if lic is not None and lic.get("type")=="file" and lic.text in z.namelist():
            info["licenseFileSha256"]=hashlib.sha256(z.read(lic.text)).hexdigest()
        repo=md.find("{*}repository")
        if repo is not None:info["repositoryCommit"]=repo.get("commit")
        return info
# Conservative approved expression set; exact file-license exceptions must be reviewed before a retry.
LICENSE_EXPRESSIONS={"MIT","Apache-2.0","BSD-2-Clause","BSD-3-Clause","0BSD","MS-PL","ISC","Unicode-3.0"}
LICENSE_FILES={"microsoft.testplatform.objectmodel/17.0.0":"511d5819fef5b09d6977cdd79399ff9c229debc8acd4dc9c6cd849f10b563536"}
SOURCE_ONLY_LICENSE_IDS={("xunit.abstractions","2.0.3"),("microsoft.testplatform.objectmodel","17.0.0")}
def license_ok(identity, info):
    if identity=="xunit.abstractions/2.0.3":
        # Legacy package predates SPDX; exact archive and NuSpec URL reviewed against
        # https://github.com/xunit/abstractions.xunit/blob/main/license.txt (Apache-2.0).
        return (info["sha256"]=="d03d72fc2df8880448f7a81bddb00e1bcb5c18f323c7e7cc69b4cfa727469403"
            and info["licenseType"] is None
            and info["licenseUrl"]=="https://raw.githubusercontent.com/xunit/xunit/master/license.txt")
    if info["licenseType"]=="expression":return info["license"] in LICENSE_EXPRESSIONS
    return LICENSE_FILES.get(identity) is not None and LICENSE_FILES[identity]==info.get("licenseFileSha256")
def safe_extract(z,dest):
    check(len(z.namelist())==len(set(z.namelist())),"Duplicate archive member")
    for e in z.infolist():
        target=pathlib.PurePosixPath(e.filename)
        check(not target.is_absolute() and ".." not in target.parts and not (e.external_attr>>16 & 0o170000)==0o120000,"Unsafe archive member")
    z.extractall(dest)
def audit():
    import io
    evidence={}
    tools={}
    for name,(size,digest) in TOOL_ARCHIVES.items():
        data=archive_bytes(name,TOOL_VERSION)
        check(len(data)==size and hashlib.sha256(data).hexdigest()==digest,"Tool archive mismatch "+name)
        info=meta(data,name,TOOL_VERSION)
        check(info["repositoryCommit"]==TOOL_COMMIT and info["license"]=="MIT","Wrong tool source/license")
        tools[name]=data
        evidence[name+"/"+TOOL_VERSION]=info
    with zipfile.ZipFile(io.BytesIO(tools["mutato"])) as z:
        settings=[n for n in z.namelist() if n.endswith("/DotnetToolSettings.xml")]
        check(len(settings)==1,"Unexpected stub tool settings")
        xml=ET.fromstring(z.read(settings[0]))
        maps=[e for e in xml.iter() if e.tag.rsplit("}",1)[-1]=="RuntimeIdentifierPackage" and e.attrib.get("RuntimeIdentifier")=="linux-x64"]
        check(len(maps)==1 and maps[0].attrib.get("Id")=="mutato.linux-x64","Stub RID package mismatch")
    with zipfile.ZipFile(io.BytesIO(tools["mutato.linux-x64"])) as z:
        settings=ET.fromstring(z.read(TOOL_ROOT+"/DotnetToolSettings.xml"))
        check(any(e.attrib.get("Name")=="mutato" and e.attrib.get("EntryPoint")=="Mutato.Cli" and e.attrib.get("Runner")=="executable" for e in settings.iter()),"Wrong tool entry point")
        deps=[n for n in z.namelist() if n.endswith(".deps.json")]
        check(len(deps)==3,"Unexpected embedded dependency manifests")
        graph=set()
        for path in deps:
            obj=json.loads(z.read(path))
            graph |= {tuple(k.lower().rsplit("/",1)) for k,v in obj["libraries"].items() if v["type"]=="package"}
        check(graph==set(EMBEDDED.items()),"Embedded graph mismatch")
        check(not (graph&SOURCE_ONLY_LICENSE_IDS),"Source-only license exception appears in embedded runtime graph")
        runtime=json.loads(z.read(TOOL_ROOT+"/Mutato.Cli.runtimeconfig.json"))
        check(runtime["runtimeOptions"]["tfm"]=="net10.0" and runtime["runtimeOptions"]["framework"]["name"]=="Microsoft.NETCore.App" and runtime["runtimeOptions"]["framework"]["version"]=="10.0.0","Tool runtime mismatch")
        check(TOOL_ROOT+"/Mutato.Cli" in z.namelist(),"Tool apphost missing")
        wrapper_member=TOOL_ROOT+"/csc-mutato"
        check(z.namelist().count(wrapper_member)==1,"Exact C# wrapper member missing or duplicated")
        wrapper_bytes=z.read(wrapper_member)
        check(len(wrapper_bytes)==78352 and hashlib.sha256(wrapper_bytes).hexdigest()=="eebef3d8ced58025f6b4f1cda2666dc895c77d1a774936518878f87336f6238f","C# wrapper bytes differ")
        check((z.getinfo(wrapper_member).external_attr>>16)==0o100644,"Unexpected archived C# wrapper mode")
    for name,ver in sorted(set(EMBEDDED.items())|SOURCE_REFS):
        data=archive_bytes(name,ver)
        if (name,ver)==("microsoft.testplatform.objectmodel","17.0.0"):
            check(len(data)==2963393 and hashlib.sha256(data).hexdigest()=="c7422742326ac2c19ce762c79f6a8ea7084f20195403b171a3cd1aba17d305ae","Source-only ObjectModel archive mismatch")
        if (name,ver)==("xunit.abstractions","2.0.3"):
            check(len(data)==75155 and hashlib.sha256(data).hexdigest()=="d03d72fc2df8880448f7a81bddb00e1bcb5c18f323c7e7cc69b4cfa727469403","Legacy xUnit archive mismatch")
        evidence[name+"/"+ver]=meta(data,name,ver)
    assets=actual_graph()
    packages={}
    declared=set()
    for path,row in assets.items():
        for identity,content in row["libraries"].items():
            check(identity not in packages or packages[identity]==content,"Conflicting package hashes")
            packages[identity]=content
        declared|={(d["name"],d["version"]) for d in row["downloadDependencies"]}
    cached=set()
    for arc in PKGS.rglob("*.nupkg"):
        parts=arc.relative_to(PKGS).parts
        check(len(parts)==3 and parts[2]==parts[0]+"."+parts[1]+".nupkg","Unexpected package cache layout")
        cached.add((parts[0],parts[1]))
    package_ids={tuple(x.rsplit("/",1)) for x in packages}
    check(package_ids<=cached and cached-package_ids<=declared,"Unexpected/missing restore package identity")
    check(cached==EXACT_RESTORE and (package_ids|declared)<=EXACT_RESTORE,"Restore identities differ from reviewed pilot graph; re-review required")
    check(not (SOURCE_ONLY_LICENSE_IDS & (cached|package_ids|declared)),"Source-only license exception appears in actual restore or SDK download graph")
    check(not any(name == "fluentassertions" for name,ver in cached|package_ids|declared), "Unused FluentAssertions unexpectedly present in isolated restore; stop")
    check(("xunit.v3","4.0.4") in cached and ("microsoft.testing.platform","2.5.3") in cached and not any(n=="xunit.v3.mtp-off" for n,v in cached),"Native MTP graph differs")
    for name,ver in sorted(cached):
        identity=name+"/"+ver
        arc=PKGS/name/ver/(name+"."+ver+".nupkg")
        metadata=json.loads((arc.parent/".nupkg.metadata").read_text())
        data=arc.read_bytes()
        content=metadata.get("contentHash","")
        check(metadata.get("source")=="https://api.nuget.org/v3/index.json" and len(base64.b64decode(content,validate=True))==64,"Package source/hash mismatch "+identity)
        if identity in packages:check(content==packages[identity].removeprefix("sha512-"),"Asset hash mismatch "+identity)
        check((arc.parent/(arc.name+".sha512")).read_text().strip()==base64.b64encode(hashlib.sha512(data).digest()).decode(),"Signed archive hash mismatch "+identity)
        check(data==archive_bytes(name,ver),"Public archive bytes mismatch "+identity)
        info=meta(data,name,ver)
        if LANE.public_baseline is not None and identity==LANE.public_baseline[0]:
            _,size,digest,license_name,commit=LANE.public_baseline
            check(len(data)==size and info["sha256"]==digest and info["license"]==license_name and info["repositoryCommit"]==commit,"Reviewed public baseline changed")
        if identity in evidence:check(info==evidence[identity],"Prior package evidence mismatch")
        evidence[identity]=info
        shutil.copyfile(arc,FEED/arc.name)
    vulnerabilities={}
    sources=[]
    for row in json.loads(get("https://api.nuget.org/v3/vulnerabilities/index.json")):
        data=get(row["@id"]); doc=json.loads(data)
        sources.append({"name":row["@name"],"updated":row["@updated"],"sha256":hashlib.sha256(data).hexdigest(),"entries":len(doc)})
        for key,val in doc.items():vulnerabilities.setdefault(key.lower(),[]).extend(val)
    check({x["name"] for x in sources}=={"base","update"},"Missing vulnerability sources")
    hits=[]
    for identity in sorted(evidence):
        name,ver=identity.rsplit("/",1)
        for a in vulnerabilities.get(name,[]):
            if in_range(a["versions"],ver):hits.append({"identity":identity,"url":a["url"],"severity":a["severity"]})
    unknown=[i for i,v in evidence.items() if not license_ok(i,v)]
    save("dependency-audit.json",{"toolCommit":TOOL_COMMIT,"toolArchives":TOOL_ARCHIVES,"embedded":EMBEDDED,"sourceRefs":sorted(SOURCE_REFS),"actualRestore":sorted(cached),"packages":evidence,"advisorySources":sources,"advisories":hits,"unapprovedLicenses":sorted(unknown),"legacyLicenseEvidence":{"xunit.abstractions/2.0.3":{"spdx":"Apache-2.0","officialProjectLicense":"https://github.com/xunit/abstractions.xunit/blob/main/license.txt","exactArchiveSha256":"d03d72fc2df8880448f7a81bddb00e1bcb5c18f323c7e7cc69b4cfa727469403","sourceOnly":True,"provenance":"source-level compile reference only; forbidden in embedded/runtime/restore graph"},"microsoft.testplatform.objectmodel/17.0.0":{"license":"Microsoft .NET library test/develop license; exact LICENSE_NET.txt","licenseFileSha256":"511d5819fef5b09d6977cdd79399ff9c229debc8acd4dc9c6cd849f10b563536","exactArchiveSha256":"c7422742326ac2c19ce762c79f6a8ea7084f20195403b171a3cd1aba17d305ae","sourceOnly":True,"provenance":"source-level PrivateAssets compile reference only; forbidden in embedded/runtime/restore graph"}}})
    check(not hits,"Unapproved advisories; no tool execution")
    check(not unknown,"Unreviewed license metadata; no tool execution")
    check(len(evidence)==LANE.audit_count,"Reviewed package audit universe differs")
    with zipfile.ZipFile(io.BytesIO(tools["mutato.linux-x64"])) as z:safe_extract(z,TOOL_DIR)
    app=TOOL_DIR/TOOL_ROOT/"Mutato.Cli"
    app.chmod(0o755)
    # The exact verified RID archive stores this apphost as 0644. The C# compiler
    # wrapper must be executable on Linux before the tool directory is mounted read-only.
    wrapper=regular(TOOL_DIR/wrapper_member,TOOL_DIR)
    check(wrapper.read_bytes()==wrapper_bytes,"Extracted C# wrapper differs")
    wrapper.chmod(0o755)
    check(wrapper.read_bytes()==wrapper_bytes and stat.S_IMODE(wrapper.stat().st_mode)==0o755,"C# wrapper mode/bytes differ")
    save("wrapper-identity.json",{"member":wrapper_member,"size":len(wrapper_bytes),"sha256":sha(wrapper),"mode":"0755","bytesUnchanged":True})
    save("frozen-inputs.json",{"graph":actual_graph(),"packages":inventory(PKGS),"feed":inventory(FEED),"tool":inventory(TOOL_DIR)})
def verify_frozen():
    verify_source()
    check(git("diff","HEAD","--binary")== (HOST_EVIDENCE/"clone-only.patch").read_bytes(),"Unexpected clone changes")
    check(CONFIG_PATH.read_bytes()==(HOST_EVIDENCE/"scope-config.json").read_bytes(),"Config changed")
    check((REPO/"NuGet.Config").read_bytes()==(HOST_EVIDENCE/"offline.config").read_bytes(),"Offline config changed")
    compare_inputs()
def build_outputs():
    output={}
    for project in CLONE_ONLY:
        d=(REPO/project).parent
        for folder in ("bin","obj"):
            p=d/folder
            if p.exists():output[str(p.relative_to(REPO))]=inventory(p)
    return output

def verify_baseline():
    verify_frozen()
    inventory_json=json.loads(regular(OUT/"compile.json",OUT).read_text(encoding="utf-8-sig"))
    compiled=inventory_json["Items"]["Compile"]
    paths=[]
    for item in compiled:
        full=item["FullPath"]
        check(full.startswith("/work/repo/"),"Compile outside exact clone")
        paths.append(full.removeprefix("/work/repo/"))
    check(len(paths)==len(set(paths)) and set(paths)==set(SOURCE_BLOBS),"Ordinary Compile inventory differs")
    save("compile-inventory.json",{"items":[{"path":p,"gitBlob":blob(REPO/p),"allowed":p==SOURCE_FILE} for p in sorted(paths)]})
    if LANE.expected_test_compile:
        test_compile=json.loads(regular(OUT/"test-compile.json",OUT).read_text(encoding="utf-8-sig"))
        compiled_tests=[item["FullPath"] for item in test_compile["Items"]["Compile"]]
        expected_tests=set(LANE.expected_test_compile)
        check(len(compiled_tests)==len(expected_tests) and set(compiled_tests)==expected_tests,"Unexpected test compile inputs")
        save("test-compile-inventory.json",{"items":sorted(compiled_tests)})
    doc=ET.parse(regular(OUT/"baseline/baseline.xml",OUT)).getroot()
    tests=list(doc.iter("test"))
    names=[t.attrib.get("type","")+"."+t.attrib.get("method","") for t in tests]
    check(len(tests)==len(SELECTED) and set(names)==set(SELECTED) and all(t.attrib.get("result")=="Pass" for t in tests),"Baseline tests differ or fail")
    save("baseline-summary.json",{"passed":names})
    # Audit result is host-owned; copy only structured baseline evidence.
    shutil.copyfile(regular(OUT/"baseline/baseline.xml",OUT),HOST_EVIDENCE/"baseline.xml")
    check(set(inventory(CONFIG_PATH.parent))=={"config.json"},"Unexpected Mutato state/history before setup")
    save("baseline-build-outputs.json",build_outputs())
    save("baseline-untracked.json",git("ls-files","--others","--exclude-standard").decode().splitlines())
def verify_setup():
    verify_frozen()
    check(build_outputs()==json.loads((HOST_EVIDENCE/"baseline-build-outputs.json").read_text()),"Setup created or modified build outputs")
    check(set(inventory(CONFIG_PATH.parent))=={"config.json"},"Setup created unexpected Mutato history/config")
    check(git("ls-files","--others","--exclude-standard").decode().splitlines()==json.loads((HOST_EVIDENCE/"baseline-untracked.json").read_text()),"Setup created unexpected untracked files")
    setup=json.loads(regular(OUT/"setup.json",OUT).read_text())
    check(setup.get("directory")=="/work/repo" and setup.get("config")==".mutato/config.json" and setup.get("source")=="config","Setup did not select pinned config")
    check(setup.get("targets")==[TARGET] and setup.get("suites")==[{"project":TEST,"referencesMutatoTesting":False}],"Unexpected setup target/suite or hooks")
    check(all(setup.get(k) is None for k in ("problem","configProblem","latestRun","runInProgress")),"Setup reports problem/history")
    save("setup-summary.json",{"directory":"/work/repo","config":".mutato/config.json","targets":[TARGET],"suites":[TEST],"hooks":False,"noMutation":True,"rawSetupSha256":sha(regular(OUT/"setup.json",OUT))})
    # Publish only validated, fixed-schema summary, not free-form tool output.

def verify_score_preflight():
    verify_setup()
    # No prior run catalog, stamp, or instrumented output is available to this fresh clone.
    check(not any(p.name=="mutato" and p.parent.name=="obj" for p in REPO.rglob("mutato")),"Prior instrument cache")
    check(not any(p.name.startswith("mutato-") and p.parent.name=="bin" for p in REPO.rglob("mutato-*")),"Prior instrumented output")
    check(not (ROOT/"fresh-mutato-cache").exists(),"Prior user cache")
    check(not any((OUT/n).exists() for n in ("mutation.json","mutation.log","wrapper.log")),"Prior scoring artifacts")
    preflight={"freshClone":True,"priorCatalog":False,"priorCache":False,"history":False,
        "reuse":False,"precompile":False,"workers":1,"allowlist":["/work/repo/"+SOURCE_FILE],
        "selected":SELECTED,LANE.prior_artifact_key:LANE.prior_artifact_hash}
    if LANE.property is not None:
        preflight["deterministicProperty"]={"seed":LANE.property[0],"iterations":LANE.property[1]}
    save("score-preflight.json",preflight)

def exact_json(path, root):
    def pairs(xs):
        obj={}
        for k,v in xs:
            check(k not in obj,"Duplicate JSON key in proof")
            obj[k]=v
        return obj
    p=regular(path,root)
    check(0<p.stat().st_size<=1024*1024,"Unexpected proof JSON size")
    return json.loads(p.read_bytes(),object_pairs_hook=pairs)

def verify_score():
    verify_frozen()
    check(exact_json(HOST_EVIDENCE/"score-exit.json",HOST_EVIDENCE)=={"dockerExit":0,"containerExit":0},"Scoring process did not complete")
    check(git("diff","HEAD","--binary")== (HOST_EVIDENCE/"clone-only.patch").read_bytes(),"Mutation altered tracked source")
    # Default isolated build leaves a new compiler-generated complete catalog. The report
    # itself only includes source-mapped mutants; require parity against the complete catalog.
    catalog_paths=list(REPO.rglob("mutants*.json"))
    expected=REPO/pathlib.Path(TARGET).parent/"obj/mutato/mutants.Release.json"
    check(catalog_paths==[expected],"Unexpected catalog file(s)")
    catalog=exact_json(expected,REPO)
    allowed="/work/repo/"+SOURCE_FILE
    check(isinstance(catalog,list) and 0<len(catalog)<=100,"Unexpected complete catalog count")
    source=(REPO/SOURCE_FILE).read_text(encoding="utf-8-sig")
    lines=source.splitlines(keepends=True)
    by_id={}
    for row in catalog:
        check(isinstance(row,dict) and row["File"]==allowed,"Out-of-scope catalog source")
        ident=str(row["Id"])
        check(type(row["Id"]) is int and row["Id"]>0 and ident not in by_id,"Duplicate/invalid catalog ID")
        coords=(row["StartLine"],row["StartColumn"],row["EndLine"],row["EndColumn"])
        check(all(type(x) is int and x>0 for x in coords) and coords[0]<=coords[2]<=len(lines),"Invalid catalog location")
        start=sum(map(len,lines[:coords[0]-1]))+coords[1]-1
        end=sum(map(len,lines[:coords[2]-1]))+coords[3]-1
        check(start<end<=len(source),"Invalid catalog span")
        by_id[ident]=(row,source[start:end])
    report_path=OUT/"mutation.json"
    report=exact_json(report_path,OUT)
    check(report.get("schemaVersion")=="1" and not report.get("config"),"Unexpected report version or partial/no-score configuration")
    check(set(report["files"])=={allowed},"Out-of-scope or absent report source")
    file=report["files"][allowed]
    check(file["language"]=="cs" and file["source"]==source,"Report source differs from approved original")
    check(len(report["testFiles"])==1,"Unexpected suite count")
    suite,tests=next(iter(report["testFiles"].items()))
    check(isinstance(tests,dict) and set(tests)=={"tests"},"Invalid report test schema")
    test_rows=tests["tests"]
    check(isinstance(test_rows,list) and len(test_rows)==len(SELECTED) and {t["name"] for t in test_rows}==set(SELECTED),"Observed test identities differ")
    ids={t["id"]:t["name"] for t in test_rows}
    check(len(ids)==len(SELECTED) and all(isinstance(i,str) and i for i in ids),"Invalid test IDs")
    mutants=file["mutants"]
    check(isinstance(mutants,list) and len(mutants)==len(by_id) and {m["id"] for m in mutants}==set(by_id),"Catalog/report parity failed")
    counts=collections.Counter()
    direct_kills=0
    witnesses=[]
    accepted=[]
    for m in mutants:
        row,original=by_id[m["id"]]
        expected_replacement=row["Replacement"] or "/* removed */"
        loc={"start":{"line":row["StartLine"],"column":row["StartColumn"]},"end":{"line":row["EndLine"],"column":row["EndColumn"]}}
        check(m["location"]==loc and m["replacement"]==expected_replacement and m["mutatorName"]==row["Category"],"Report/catalog mutant metadata differs")
        check(m["status"] in {"Killed","Survived","NoCoverage","Timeout","CompileError","Ignored"},"Unknown or pending mutant")
        covered=m.get("coveredBy",[])
        killed=m.get("killedBy",[])
        check(isinstance(covered,list) and isinstance(killed,list) and set(covered+killed)<=set(ids),"Unattributed/out-of-scope test identity")
        reason=m.get("statusReason","")
        check(isinstance(reason,str) and not re.search(r"\breus(?:e|ed|ing)\b",reason,re.I),"Reused verdict")
        counts[m["status"]]+=1
        if m["status"]=="Killed" and killed:
            direct_kills+=1
        if (original.strip()==LANE.witness_original and row["Replacement"].strip() in LANE.witness_replacements
            and (LANE.witness_line is None or row["StartLine"]==row["EndLine"]==LANE.witness_line)
            and (LANE.witness_category is None or row["Category"]==LANE.witness_category)):
            check(m["status"]=="Killed" and len(killed)==1 and set(killed)<=set(covered),"Activation witness not killed by an observed selected test")
            witnesses.append({"id":m["id"],"original":original,"replacement":row["Replacement"],"killedBy":[ids[k] for k in killed]})
        accepted.append({"id":m["id"],"location":loc,"mutatorName":m["mutatorName"],"original":original,
            "replacement":m["replacement"],"status":m["status"],"coveredBy":[ids[i] for i in covered],
            "killedBy":[ids[i] for i in killed],"hasStatusReason":bool(reason)})
    check(len(witnesses)==len(LANE.witness_replacements) and {w["replacement"].strip() for w in witnesses}==set(LANE.witness_replacements) and direct_kills>=len(LANE.witness_replacements),"Required direct activation witnesses missing")
    log=regular(OUT/"mutation.log",OUT)
    check(0<log.stat().st_size<=1024*1024,"Unexpected scoring log size")
    stdout=log.read_text()
    check("built + instrumented" in stdout and "reused instrumented" not in stdout,"Fresh instrumented build not attested")
    check(not re.search(r"run aborted|never scored|no trustworthy result",stdout,re.I),"Incomplete scoring run")
    baseline_lines=[l.strip() for l in stdout.splitlines() if "baseline green (" in l]
    check(baseline_lines==[f"baseline green ({len(SELECTED)} tests)"],"Mutato baseline did not attest all selected passing tests")
    wrapper_log=regular(OUT/"wrapper.log",OUT)
    check(0<wrapper_log.stat().st_size<=1024*1024,"Unexpected wrapper log size")
    rewrite_lines=[l.strip() for l in wrapper_log.read_text().splitlines() if "[csc-mutato] phase rewrite " in l]
    check(len(rewrite_lines)==1 and re.fullmatch(r"\[csc-mutato\] phase rewrite \d+ms \(1 files in scope, 1 touched\)",rewrite_lines[0]) is not None,"Fresh compiler rewrite scope/touched count differs")
    # Retain exact statuses; do not infer a score from timeout or unattributed kills.
    denominator=counts["Killed"]+counts["Survived"]+counts["NoCoverage"]
    score=(100*counts["Killed"]/denominator if denominator and not any(counts[x] for x in ("Timeout","CompileError","Ignored")) and direct_kills==counts["Killed"] else None)
    # Host-owned sanitized rows only, not tool stdout or unchecked arbitrary fields.
    save("mutation-summary.json",{"source":SOURCE_FILE,"sourceBlob":SOURCE_BLOBS[SOURCE_FILE],"observedTests":sorted(ids.values()),
        "catalogCount":len(catalog),"counts":dict(sorted(counts.items())),"directKills":direct_kills,
        "mutatoBaselinePassed":len(SELECTED),"freshWrapperScope":{"filesInScope":1,"filesTouched":1,"rewriteRecords":1,"rawWrapperLogSha256":sha(wrapper_log)},
        "restrictedScore":score,"scoreDefinition":"Killed/(Killed+Survived+NoCoverage), only if all kills attributed and no timeout/compile-error/ignored rows; one-file pilot, not package baseline",
        "witnesses":witnesses,"catalogSha256":sha(expected),"rawReportSha256":sha(report_path),"rawLogSha256":sha(log),"mutants":accepted})

def collect():
    upload=ROOT.parent/"upload"
    upload.mkdir(exist_ok=True)
    names=("identity.json","image-digest.json","scope-config.json","scope-manifest.json","clone-only.patch","dependency-audit.json",
        "package-folders.json","wrapper-identity.json","frozen-inputs.json","baseline-hostconfig.json","baseline-mounts.json","setup-hostconfig.json","setup-mounts.json",
        "compile-inventory.json","baseline.xml","baseline-summary.json","baseline-build-outputs.json","baseline-untracked.json","setup-summary.json","score-preflight.json","score-hostconfig.json","score-mounts.json","score-exit.json","mutation-summary.json")
    if LANE.expected_test_compile:
        names+=("test-compile-inventory.json",)
    for name in names:
        p=HOST_EVIDENCE/name
        if p.exists():shutil.copyfile(regular(p,HOST_EVIDENCE),upload/name)
    check(not (upload/"artifact-sha256.txt").exists(),"Duplicate upload manifest")
    (upload/"artifact-sha256.txt").write_text("".join(f"{sha(regular(p,upload))}  {p.name}\n" for p in sorted(upload.iterdir())),encoding="utf-8")
def _run(lane: LaneSpec):
    # The only callers below bind reviewed literals; no lane selector is read from argv.
    check(len(sys.argv)==4,"Expected fixed phase, disposable work directory and trusted workflow SHA")
    global ROOT, REPO, OUT, FEED, PKGS, TOOL_DIR, HOST_EVIDENCE, SOURCE, CONFIG_PATH
    global LANE, REVIEWED_INPUTS, TARGET, TEST, EXACT_RESTORE, SOURCE_FILE, TEST_FILE, SOURCE_BLOBS
    global TEST_BLOB, TEST_CSPROJ_BLOB, TEST_SUPPORT_BLOBS, CLASS, SELECTED, EXCLUDED, REVIEWED_SUBTREES, CLONE_ONLY
    ROOT = pathlib.Path(sys.argv[2])
    REPO = ROOT / "repo"
    OUT = ROOT / "evidence"
    FEED = ROOT.parent / "feed"
    PKGS = ROOT.parent / "packages"
    TOOL_DIR = ROOT.parent / "tool-extract"
    HOST_EVIDENCE = ROOT.parent / "host-evidence"
    SOURCE = sys.argv[3]  # trusted workflow event SHA, not a workflow input
    CONFIG_PATH = REPO / ".mutato/config.json"
    LANE = lane
    REVIEWED_INPUTS = lane.reviewed_inputs
    TARGET, TEST = lane.target, lane.test
    EXACT_RESTORE = {tuple(x.rsplit("/", 1)) for x in COMMON_RESTORE+lane.restore_extra}
    SOURCE_FILE, TEST_FILE = lane.source_file, lane.test_file
    SOURCE_BLOBS = dict(lane.source_blobs)
    TEST_BLOB, TEST_CSPROJ_BLOB = lane.test_blob, lane.test_csproj_blob
    TEST_SUPPORT_BLOBS = dict(lane.test_support_blobs)
    CLASS = lane.test_class
    SELECTED = [CLASS+x for x in lane.selected]
    EXCLUDED = [CLASS+x for x in lane.excluded]
    REVIEWED_SUBTREES = dict(lane.reviewed_subtrees)
    CLONE_ONLY = lane.clone_only
    {"prepare":prepare,"audit":audit,"baseline":verify_baseline,"setup":verify_setup,"score-preflight":verify_score_preflight,"score":verify_score,"collect":collect}[sys.argv[1]]()


def run_collections():
    _run(COLLECTIONS)


def run_union():
    _run(UNION)


def run_either():
    _run(EITHER)


def run_option():
    _run(OPTION)
