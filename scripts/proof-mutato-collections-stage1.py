"""Stage 1 only: acquisition/audit, native benign baseline, ordinary compile inventory, no-build Mutato setup. No mutation or instrumentation."""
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

ROOT = pathlib.Path(sys.argv[2])
REPO = ROOT / "repo"
OUT = ROOT / "evidence"
FEED = ROOT.parent / "feed"
PKGS = ROOT.parent / "packages"
TOOL_DIR = ROOT.parent / "tool-extract"
HOST_EVIDENCE = ROOT.parent / "host-evidence"
SOURCE = "2db9a75d4e2488c910112639f608acd145c4e4dc"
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


TARGET = "src/ResulTus.Collections/ResulTus.Collections.csproj"
TEST = "tests/ResulTus.Collections.Tests/ResulTus.Collections.Tests.csproj"
SOURCE_FILE = "src/ResulTus.Collections/TraversalReport.cs"
TEST_FILE = "tests/ResulTus.Collections.Tests/TraversalReportTests.cs"
SOURCE_BLOBS = {
    "src/ResulTus.Collections/ResultCollectionAsyncExtensions.cs": "18da420411aefd0ec040d62bb4f980c9d7e8cc73",
    "src/ResulTus.Collections/ResultCollectionExtensions.cs": "8fbeadbb88e8f2912c1776cbf7c3bb7a87f83b7c",
    "src/ResulTus.Collections/ResultTraversalExtensions.cs": "6770aa2858954fd010667b4992394b8dae84cbe0",
    SOURCE_FILE: "fbf0ea30c391d3eac95e7e777f61be2b87d12d2f",
    "src/ResulTus.Collections/TypedResultCollectionExtensions.cs": "5fd99df181d70d2888bb9b73015f52b9bb7e4cf0",
    "src/ResulTus.Collections/UnitResultCollectionExtensions.cs": "76772a28515888c3bfac5c1eb00574b506f0c865",
}
TEST_BLOB = "953ac19f12d36446512e7d3ec9f17173b94f5deb"
TEST_CSPROJ_BLOB = "b96f043d80deed500d5ae5095286e4933ba57b62"
TEST_SUPPORT_BLOBS = {
    "tests/ResulTus.Collections.Tests/Usings.cs": "cce20325422a488b4ca36ee27849c4ea6cbfd4be",
    "tests/Shared/AllocationProbe.cs": "ed7e247d4fe97f4ce240fe5e7cb5d458f9f23980",
    "tests/Shared/PropertyChecks.cs": "11b114ee1494bdc14a2169190adfade35f048b3c",
}
CLASS = "ResulTus.Collections.Tests.TraversalReportTests."
SELECTED = [CLASS+"TraverseAll_MixedSinglePass_PreservesIndicesAndNullErrors", CLASS+"TraverseAll_EmptyAndAllFailures_DistinguishCounts"]
EXCLUDED = [CLASS+x for x in ("TraverseAll_ValueTier_PreservesError","TraverseAll_SelectorThrows_DisposesAndPropagates",
    "TraverseAllAsync_Mixed_PreservesOrder","TraverseAllAsync_ValueTier_PreservesFailure",
    "TraverseAllAsync_CancellationAfterSelector_StopsAndDisposes","TraverseAllAsync_PreCancelled_DoesNotEnumerate",
    "TraverseAll_NullArguments_Throws","TraverseAllAsync_NullArguments_Throws",
    "TraverseAllAsync_CancellationDuringFinalMove_Propagates","TraverseAll_ValueTier_DefaultAndNullSuccess_Preserved",
    "TraverseAllAsync_SelectorFaults_Disposes","TraverseAllAsync_ForwardsToken")]
TOOL_VERSION = "0.9.15"
TOOL_COMMIT = "159c39341e87b199a1151f1827148071c9d9e14d"
TOOL_ARCHIVES = {"mutato": (29790,"11bd35b765769caa701aa5afff041591030d22e54ceb3d4c39d0277dd8d53781"),
    "mutato.linux-x64": (43194549,"030c29afbc4984998c3b487225ffad228b802f42292882066f8346aa44611a91")}
TOOL_ROOT = "tools/net10.0/linux-x64"
EMBEDDED = dict(item.rsplit("/",1) for item in """fsharp.compiler.service/43.14.102 fsharp.core/11.0.102 gitreader.core/1.20.0 gitreader/1.20.0 google.protobuf/3.37.1 microsoft.codeanalysis.csharp/5.13.0 microsoft.codeanalysis.common/5.13.0 system.commandline.staticcompletions/3.0.1 system.commandline/3.0.1 wcwidth/4.0.1 xenoatom.ansi/1.7.1 xenoatom.msbuildpipelogger/2.0.3 xenoatom.terminal.ui/3.13.0 xenoatom.terminal/2.7.0""".split())
SOURCE_REFS = {tuple(x.rsplit("/",1)) for x in """microsoft.codeanalysis.bannedapianalyzers/5.6.0 grpc.tools/2.86.0 microsoft.testing.platform.servermode.client.sources/2.5.3 microsoft.testing.platform/2.3.1 microsoft.testing.extensions.trxreport.abstractions/2.3.1 microsoft.testplatform.objectmodel/17.0.0 xunit.abstractions/2.0.3 xunit.v3.extensibility.core/3.0.0 xunit.v3.extensibility.core/4.0.0 xunit.v3.runner.common/3.0.0 xunit.v3.runner.common/4.0.0""".split()}
CONFIG_PATH = REPO / ".mutato/config.json"
CLONE_ONLY = ("src/ResulTus/ResulTus.csproj", TARGET, "src/ResulTus.Extensions/ResulTus.Extensions.csproj", TEST)
def save(name, value):
    (HOST_EVIDENCE/name).write_text(json.dumps(value,indent=2,sort_keys=True)+"\n", encoding="utf-8")
def verify_source():
    check(git("rev-parse","HEAD").decode().strip()==SOURCE,"Wrong release source")
    check(git("rev-parse","HEAD^{tree}").decode().strip()=="0a0826d427e62fa3e7fd8b9725a279553fde77e2","Wrong release tree")
    check(not git("remote").strip(),"Unexpected remote")
    for path, digest in {**SOURCE_BLOBS, **TEST_SUPPORT_BLOBS, TEST_FILE:TEST_BLOB}.items():
        check(blob(REPO/path)==digest,"Source/test file differs: "+path)
def prepare():
    verify_source()
    check(blob(REPO/TEST)==TEST_CSPROJ_BLOB,"Original test project metadata differs")
    test=(REPO/TEST_FILE).read_text()
    actual=re.findall(r"public (?:async Task|void) (TraverseAll\w+)\(",test)
    check(len(actual)==14 and set(CLASS+x for x in actual)==set(SELECTED+EXCLUDED),"Test manifest differs")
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
            s=s.replace("</Project>",'  <ItemGroup><Compile Include="TraversalReportTests.cs" /><Using Include="Xunit" /><Using Include="ResulTus" /><Using Include="ResulTus.Collections" /></ItemGroup>\n</Project>')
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
    save("scope-manifest.json",{"source":SOURCE,"sourceBlobs":SOURCE_BLOBS,"selected":SELECTED,"excluded":EXCLUDED,"allowedFile":SOURCE_FILE,"mode":"setup-only-no-mutation","originalTestProjectBlob":TEST_CSPROJ_BLOB,"unchangedTestSupportBlobs":TEST_SUPPORT_BLOBS,"cloneOnlyDependencyRemoval":"FluentAssertions unused in exact isolated test subset; original repository dependency and Usings.cs remain unchanged"})
    for name,url in [("online","https://api.nuget.org/v3/index.json"),("offline","/feed")]:
        (ROOT/(name+".config")).write_text(f'<configuration><packageSources><clear/><add key="{name}" value="{url}"/></packageSources><fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>')
    (HOST_EVIDENCE/"offline.config").write_bytes((ROOT/"offline.config").read_bytes())
    (ROOT/"selected-tests.txt").write_text("\n".join(SELECTED)+"\n")
    save("identity.json",{"source":SOURCE,"tree":"0a0826d427e62fa3e7fd8b9725a279553fde77e2","toolCommit":TOOL_COMMIT,"toolVersion":TOOL_VERSION})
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
    with zipfile.ZipFile(io.BytesIO(tools["mutato.linux-x64"])) as z:safe_extract(z,TOOL_DIR)
    app=TOOL_DIR/TOOL_ROOT/"Mutato.Cli"
    app.chmod(0o755)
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
    doc=ET.parse(regular(OUT/"baseline/baseline.xml",OUT)).getroot()
    tests=list(doc.iter("test"))
    names=[t.attrib.get("type","")+"."+t.attrib.get("method","") for t in tests]
    check(len(tests)==2 and set(names)==set(SELECTED) and all(t.attrib.get("result")=="Pass" for t in tests),"Baseline tests differ or fail")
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
def collect():
    upload=ROOT.parent/"upload"
    upload.mkdir(exist_ok=True)
    names=("identity.json","image-digest.json","scope-config.json","scope-manifest.json","clone-only.patch","dependency-audit.json",
        "package-folders.json","frozen-inputs.json","baseline-hostconfig.json","baseline-mounts.json","setup-hostconfig.json","setup-mounts.json",
        "compile-inventory.json","baseline.xml","baseline-summary.json","baseline-build-outputs.json","baseline-untracked.json","setup-summary.json")
    for name in names:
        p=HOST_EVIDENCE/name
        if p.exists():shutil.copyfile(regular(p,HOST_EVIDENCE),upload/name)
    check(not (upload/"artifact-sha256.txt").exists(),"Duplicate upload manifest")
    (upload/"artifact-sha256.txt").write_text("".join(f"{sha(regular(p,upload))}  {p.name}\n" for p in sorted(upload.iterdir())),encoding="utf-8")
if __name__=="__main__":
    {"prepare":prepare,"audit":audit,"baseline":verify_baseline,"setup":verify_setup,"collect":collect}[sys.argv[1]]()
