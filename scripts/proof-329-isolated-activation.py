"""Disposable #329 benign activation proof. No source mutation occurs outside Stryker's isolated container."""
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
TOOL = "dotnet-stryker.5.2.0.nupkg"
TOOL_SHA = "a5085504e781020f9f9096321c4d79aed586714bef4df7879526df90f07846b2"
SOURCE = "462d559e08478f72fb16265897c6b9d48df2fac1"
ALLOW = ("yamldotnet", "18.1.0", "https://github.com/advisories/GHSA-r5w3-c3gf-w53h")
LANES = {
    "core": {
        "project": "ResulTus", "test": "ResulTus.Tests",
        "file": "Result.cs", "blob": "8acbb0f8cb67fbd3b463c44e1e8937027054e582",
        "span": [11129,11186], "line": 262,
        "original": "cancellationToken.ThrowIfCancellationRequested();", "replacement": ";",
        "tests": ["ResulTus.Tests.TryAsyncContractTests.TryAsync_WithCancelledToken_ShouldThrowWithoutRunningTheDelegate"],
        "test_file": "TryAsyncContractTests.cs", "test_blob": "8e73771b229ae6d06af06bc34c99cd3e97413382",
    },
    "extensions": {
        "project": "ResulTus.Extensions", "test": "ResulTus.Extensions.Tests",
        "file": "ResultExtensions.cs", "blob": "df6ece83a1b29ad265db14b946bb12c9106fdf24",
        "span": [5320,5391], "line": 111,
        "original": "!first.TryGetValue(out var firstValue, out var firstError)",
        "replacement": "first.TryGetValue(out var firstValue, out var firstError)",
        "tests": [
            "ResulTus.Extensions.Tests.CombineContractTests.Combine_ShouldExposeNamedTupleElementsInArgumentOrder",
            "ResulTus.Extensions.Tests.CombineContractTests.Combine_ShouldKeepTheFirstErrorWhenBothFail"],
        "test_file": "CombineContractTests.cs", "test_blob": "280552ca9c1274d13aacce224a67efeae3050e76",
    },
}
LANE = LANES[sys.argv[3]]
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
    req = urllib.request.Request(url, headers={"Cache-Control": "no-cache"})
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
def source_path():
    return REPO / "src" / LANE["project"] / LANE["file"]
def test_path():
    return REPO / "tests" / LANE["test"] / LANE["test_file"]
def prepare():
    check(git("rev-parse","HEAD").decode().strip() == SOURCE, "Wrong release source")
    check(blob(source_path()) == LANE["blob"] and blob(test_path()) == LANE["test_blob"], "Witness source/test changed")
    raw = source_path().read_text(encoding="utf-8")
    a,b = LANE["span"]
    slice_text = raw.encode("utf-16-le")[a*2:b*2].decode("utf-16-le")
    check(LANE["original"] in slice_text and LANE["original"] in raw.splitlines()[LANE["line"]-1], "Witness span changed")
    projects = {"ResulTus", LANE["project"]}
    paths = [REPO / "src" / p / (p+".csproj") for p in sorted(projects)]
    paths.append(REPO / "tests" / LANE["test"] / (LANE["test"]+".csproj"))
    for p in paths:
        s = p.read_text(encoding="utf-8")
        old = "<TargetFrameworks>net8.0;net9.0;net10.0;net11.0</TargetFrameworks>"
        check(s.count(old)==1, "Unexpected target frameworks")
        s=s.replace(old,"<TargetFramework>net10.0</TargetFramework>")
        if p == paths[-1]:
            old='<PackageReference Include="xunit.v3.mtp-off" />'
            check(s.count(old)==1,"Unexpected xUnit reference")
            s=s.replace(old,'<PackageReference Include="xunit.v3" VersionOverride="4.0.4" />')
            check(s.count("<IsTestProject>true</IsTestProject>")==1,"Unexpected test project metadata")
            s=s.replace("<IsTestProject>true</IsTestProject>","<IsTestProject>true</IsTestProject>\n    <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>\n    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>")
            s=s.replace("</Project>",'  <ItemGroup><Compile Include="Usings.cs" /><Compile Include="'+LANE["test_file"]+'" /></ItemGroup>\n</Project>')
        p.write_text(s,encoding="utf-8")
    (HOST_EVIDENCE/"clone-only.patch").write_bytes(git("diff","HEAD","--binary"))
    shutil.copyfile(HOST_EVIDENCE/"clone-only.patch",OUT/"clone-only.patch")
    (HOST_EVIDENCE/"lane.json").write_text(json.dumps(LANE,indent=2))
    shutil.copyfile(HOST_EVIDENCE/"lane.json", OUT/"lane.json")
    (ROOT/"selected-tests.txt").write_text("\n".join(LANE["tests"])+"\n")
    cfg={"stryker-config":{"project":LANE["project"]+".csproj","configuration":"Release",
        "target-framework":"net10.0","test-runner":"mtp","concurrency":1,
        "coverage-analysis":"off","mutation-level":"Standard","additional-timeout":5000,
        "timeout-ratio":1.5,"thresholds":{"high":80,"low":60,"break":0},
        "reporters":["html","json","cleartext"],
        "mutate":["**/"+LANE["file"]+"{"+str(a)+".."+str(b)+"}"],
        "test-case-filter":"|".join("FullyQualifiedName="+x for x in LANE["tests"])}}
    (ROOT/"stryker-config.json").write_text(json.dumps(cfg,indent=2))
    for name,url in [("online", "https://api.nuget.org/v3/index.json"),("offline","/feed")]:
        (ROOT/(name+".config")).write_text(f'<configuration><packageSources><clear/><add key="{name}" value="{url}"/></packageSources><fallbackPackageFolders><clear/></fallbackPackageFolders></configuration>')
    for name in ("stryker-config.json","selected-tests.txt","offline.config"):
        shutil.copyfile(ROOT/name,HOST_EVIDENCE/name)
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
def audit():
    # Tool package is read only as bytes; never load or invoke it on the acquisition host.
    p=FEED/TOOL
    p.write_bytes(get("https://api.nuget.org/v3-flatcontainer/dotnet-stryker/5.2.0/"+TOOL))
    check(sha(p)==TOOL_SHA,"Tool archive mismatch")
    with zipfile.ZipFile(p) as z:
        check(z.testzip() is None,"Tool CRC mismatch")
        d=json.loads(z.read("tools/net10.0/any/Stryker.CLI.deps.json"))
    tools={tuple(k.lower().split("/")) for k,v in d["libraries"].items() if v["type"]=="package"}
    tools.add(("dotnet-stryker","5.2.0"))
    check(len(tools)==78 and ALLOW[:2] in tools,"Unexpected tool embedded graph")
    # Upstream source lock identities not explicit in CLI deps, conservatively audit as well.
    lock_only={("dotnet.reproduciblebuilds","2.0.5"),("microsoft.testplatform","18.12.0"),
        ("microsoft.testplatform.portable","18.12.0"),("microsoft.testing.platform.servermode.client.sources","2.5.3"),
        ("microsoft.web.librarymanager.build","3.0.114"),("system.security.cryptography.xml","10.0.15")}
    assets=set()
    archives={}
    declared={}
    paths=list(REPO.rglob("project.assets.json"))
    check(paths, "No actual restore assets")
    def audit_archive(name,ver,expected=None):
        identity=name+"/"+ver
        arc=PKGS/name/ver/(name+"."+ver+".nupkg")
        check(arc.is_file() and not arc.is_symlink(),"Missing exact restored package archive: "+identity)
        metadata=json.loads((arc.parent/".nupkg.metadata").read_text())
        content_hash=metadata.get("contentHash","")
        check(len(base64.b64decode(content_hash,validate=True))==64,"Malformed NuGet content hash: "+identity)
        check(metadata.get("source")=="https://api.nuget.org/v3/index.json","Unexpected restored package source: "+identity)
        if expected is not None:
            check(len(base64.b64decode(expected,validate=True))==64,"Malformed asset content hash: "+identity)
            check(content_hash==expected,"NuGet restored content hash differs from asset graph: "+identity)
        # Compare raw signed archive SHA512 separately, plus independently downloaded exact public bytes.
        # https://github.com/NuGet/Home/wiki/Nupkg-Metadata-File
        if identity not in archives:
            content=arc.read_bytes()
            raw_digest=base64.b64encode(hashlib.sha512(content).digest()).decode()
            check((arc.parent/(arc.name+".sha512")).read_text().strip()==raw_digest,"Cached signed archive SHA512 mismatch: "+identity)
            official_url="https://api.nuget.org/v3-flatcontainer/"+name+"/"+ver+"/"+arc.name
            official=get(official_url)
            check(content==official,"Cached bytes differ from independent official public archive: "+identity)
            with zipfile.ZipFile(arc) as z:
                check(z.testzip() is None,"Restored package CRC mismatch: "+identity)
            archives[identity]={"archiveSha256":hashlib.sha256(content).hexdigest(),
                "rawSignedSha512":raw_digest,"nugetContentSha512":content_hash,
                "assetContentSha512":expected,"downloadOnly":expected is None,
                "source":metadata["source"],"officialArchive":official_url,"publicBytesIdentical":True}
            shutil.copyfile(arc,FEED/arc.name)
        check(archives[identity]["nugetContentSha512"]==content_hash,"Content hash differs between actual project graphs: "+identity)
    for ap in paths:
        a=json.loads(ap.read_text())
        check_folders(ap,a,record=True)
        for dep in download_declarations(a):
            declared.setdefault((dep["name"],dep["version"]),[]).append({"projectAssets":str(ap.relative_to(REPO)),**dep})
        for identity,typ in a["libraries"].items():
            if typ["type"]=="project":continue
            check(typ["type"]=="package", "Unknown assets identity type")
            name,ver=identity.lower().split("/")
            assets.add((name,ver))
            expected=typ.get("sha512","").removeprefix("sha512-")
            audit_archive(name,ver,expected)
    cached=set()
    for arc in PKGS.rglob("*.nupkg"):
        parts=arc.relative_to(PKGS).parts
        check(len(parts)==3 and parts[2]==parts[0]+"."+parts[1]+".nupkg","Unexpected package cache layout")
        cached.add((parts[0],parts[1]))
    extras=cached-assets
    missing=assets-cached
    unknown=extras-set(declared)
    download_evidence={"libraryIdentities":sorted(assets),"cachedIdentities":sorted(cached),
        "extraCacheIdentities":sorted(extras),"missingLibraryIdentities":sorted(missing),
        "unknownExtraIdentities":sorted(unknown),"sdkDownloadDeclarations":[d for values in declared.values() for d in values]}
    (HOST_EVIDENCE/"cache-identities.json").write_text(json.dumps(download_evidence,indent=2))
    print("Cache extra identities:",sorted(extras),"missing:",sorted(missing),"unknown:",sorted(unknown),flush=True)
    check(not missing and not unknown,"Unknown cache identity or missing library archive; stop for review")
    for name,ver in sorted(extras):
        audit_archive(name,ver)
        archives[name+"/"+ver]["downloadDeclarations"]=declared[(name,ver)]
    # Only actual library packages + explicitly declared exact downloads that are present.
    check(cached==assets|extras and set(archives)=={n+"/"+v for n,v in cached},"Incomplete archive audit")
    check(("xunit.v3","4.0.4") in assets and ("microsoft.testing.platform","2.5.3") in assets, "Actual MTP graph not established")
    check(not(any(x[0]=="xunit.v3.mtp-off" for x in assets)),"Unexpected old runner")
    identities=cached|tools|lock_only
    data={}
    evidence=[]
    for row in json.loads(get("https://api.nuget.org/v3/vulnerabilities/index.json")):
        b=get(row["@id"]);j=json.loads(b)
        evidence.append({"name":row["@name"],"updated":row["@updated"],"sha256":hashlib.sha256(b).hexdigest(),"entries":len(j)})
        for k,v in j.items():data.setdefault(k.lower(),[]).extend(v)
    check({x["name"] for x in evidence}=={"base","update"},"Missing NuGet vulnerability data")
    hits=set()
    for name,ver in sorted(identities):
        for a in data.get(name,[]):
            if in_range(a["versions"],ver):
                identity=(name,ver,a["url"])
                check(identity!=ALLOW or a["severity"]==2,"Approved advisory severity changed")
                hits.add(identity)
    (HOST_EVIDENCE/"dependency-audit.json").write_text(json.dumps({"toolArchive":TOOL_SHA,"toolIdentities":sorted(tools),
        "lockOnly":sorted(lock_only),"actualRestore":sorted(assets),"sdkDownloaded":sorted(extras),"archives":archives,
        "advisorySources":evidence,"matches":sorted(hits),"allowlisted":ALLOW},indent=2))
    shutil.copyfile(HOST_EVIDENCE/"dependency-audit.json",OUT/"dependency-audit.json")
    check(hits=={ALLOW},"Missing approved current advisory or additional unapproved advisory; no tool execution")
    with zipfile.ZipFile(p) as z:
        for entry in z.infolist():
            target=pathlib.PurePosixPath(entry.filename)
            check(not target.is_absolute() and ".." not in target.parts and not (entry.external_attr>>16 & 0o170000)==0o120000,"Unsafe archive member")
        z.extractall(TOOL_DIR)
    check((TOOL_DIR/"tools/net10.0/any/Stryker.CLI.dll").is_file(),"Verified tool entry point missing")
    frozen={"graph":actual_graph(),"packages":inventory(PKGS),"feed":inventory(FEED),"tool":inventory(TOOL_DIR)}
    (HOST_EVIDENCE/"frozen-inputs.json").write_text(json.dumps(frozen,sort_keys=True))
    print("Dependency audit passed:",len(assets),"restore identities,",len(identities),"total; exact allowed advisory matched",flush=True)
def regular(path, root):
    rel=path.relative_to(root)
    check(not root.is_symlink() and all(not (root.joinpath(*rel.parts[:i])).is_symlink() for i in range(1,len(rel.parts)+1)), "Evidence is a symlink")
    check(stat.S_ISREG(path.lstat().st_mode),"Evidence is not a regular file")
    check(path.stat().st_nlink==1,"Unexpected linked evidence file")
    return path

def baseline():
    compare_inputs()
    check(blob(source_path())==LANE["blob"] and blob(test_path())==LANE["test_blob"],"Source/test changed")
    check(git("diff","HEAD","--binary")== (HOST_EVIDENCE/"clone-only.patch").read_bytes(),"Unexpected tracked diff before tool execution")
    for name in ("stryker-config.json","selected-tests.txt","offline.config"):
        check((ROOT/name).read_bytes()==(HOST_EVIDENCE/name).read_bytes(),"Reviewed execution input changed: "+name)
    check((REPO/"NuGet.Config").read_bytes()==(HOST_EVIDENCE/"offline.config").read_bytes(),"Offline source config changed")
    reports=list((OUT/"baseline").glob("baseline.xml"))
    check(len(reports)==1,"Exact native baseline report absent")
    xml=regular(reports[0],OUT)
    log=regular(OUT/"baseline.log",OUT)
    for name,p in [("baseline.xml",xml),("baseline.log",log)]:
        dest=HOST_EVIDENCE/name
        if dest.exists(): check(p.read_bytes()==dest.read_bytes(),"Native baseline evidence changed")
        else: shutil.copyfile(p,dest)
    doc=ET.parse(HOST_EVIDENCE/"baseline.xml").getroot()
    tests=list(doc.iter("test"))
    check(len(tests)==len(LANE["tests"]),"Native baseline test count differs")
    names=[t.attrib.get("type","")+"."+t.attrib.get("method","") for t in tests]
    check(set(names)==set(LANE["tests"]) and all(t.attrib.get("result")=="Pass" for t in tests),"Native baseline tests differ or did not pass")
    print("Native MTP baseline passed exactly",names)
    (OUT/"baseline-summary.json").write_text(json.dumps({"passed":names},indent=2))
def verify():
    baseline()
    check((OUT/"dependency-audit.json").read_bytes()==(HOST_EVIDENCE/"dependency-audit.json").read_bytes(),"Preflight evidence changed")
    check((OUT/"clone-only.patch").read_bytes()==(HOST_EVIDENCE/"clone-only.patch").read_bytes(),"Preflight patch evidence changed")
    check(blob(source_path())==LANE["blob"] and blob(test_path())==LANE["test_blob"],"Source/test changed")
    check(git("diff","HEAD","--binary")== (HOST_EVIDENCE/"clone-only.patch").read_bytes(), "Unexpected tracked diff after isolated mutation")
    log=(OUT/"run.log").read_text(errors="replace")
    check("Number of tests found: "+str(len(LANE["tests"]))+" for project" in log,"Stryker initial count differs")
    matches=re.findall(r"test-case-filter selected (\d+) of (\d+) tests in .*?"+re.escape(LANE["test"])+r"\.dll",log)
    check(matches and all(int(x[0])==len(LANE["tests"]) for x in matches),"Exact filtered test discovery absent")
    reports=list((OUT/"stryker").rglob("mutation-report.json"))
    check(len(reports)==1,"Expected one mutation report")
    d=json.loads(reports[0].read_text(encoding="utf-8-sig"))
    files=d["files"]; witness=[]; tested=[]; counts=collections.Counter()
    for path,f in files.items():
        for m in f.get("mutants",[]):
            counts[m["status"]]+=1
            if m["status"]=="Ignored":continue
            check(path.replace("\\","/").endswith("/"+LANE["file"]),"Mutant outside witness file")
            check(f["source"]==source_path().read_text(encoding="utf-8"),"Report source differs from exact checked-in source")
            a=m["location"]["start"];b=m["location"]["end"];lines=f["source"].splitlines(keepends=True)
            # Reporter location is one-based; recompute UTF16 offsets from exact original report source.
            start=len(("".join(lines[:a["line"]-1])+lines[a["line"]-1][:a["column"]-1]).encode("utf-16-le"))//2
            end=len(("".join(lines[:b["line"]-1])+lines[b["line"]-1][:b["column"]-1]).encode("utf-16-le"))//2
            check(LANE["span"][0]<=start<=end<=LANE["span"][1],"Mutant outside witness span")
            tested.append(m)
            if a["line"]==LANE["line"] and m.get("replacement")==LANE["replacement"]:
                original=f["source"].encode("utf-16-le")[start*2:end*2].decode("utf-16-le")
                if original==LANE["original"]:witness.append(m)
    check(len(witness)==1 and witness[0]["status"]=="Killed","Exact activation witness was not killed")
    tests={str(t["id"]):t["name"] for f in (d.get("testFiles") or {}).values() for t in f.get("tests",[])}
    killers=[tests.get(str(i),"") for i in witness[0].get("killedBy",[])]
    check(any(any(n.endswith(t) or n==t.split(".")[-1] for t in LANE["tests"]) for n in killers),"Witness killer attribution unavailable")
    check(all(k in {"Killed","Survived","NoCoverage","Timeout","CompileError","Ignored","RuntimeError"} for k in counts),"Unknown/incomplete mutation status")
    print("Exact killed witness",witness[0]["id"],killers,"counts",dict(counts))
    (OUT/"activation-summary.json").write_text(json.dumps({"witness":witness[0],"killerNames":killers,"counts":dict(counts),"selected":len(LANE["tests"])},indent=2))
def collect():
    upload=ROOT.parent/"upload"
    upload.mkdir(exist_ok=True)
    check(not upload.is_symlink(),"Host output directory must not be a symlink")
    host_files=("image-digest.json","acquisition.log","dependency-audit.json","clone-only.patch","lane.json",
        "stryker-config.json","selected-tests.txt","offline.config","frozen-inputs.json",
        "baseline-hostconfig.json","baseline-mounts.json","run-hostconfig.json","run-mounts.json",
        "baseline.xml","baseline.log","package-folders.json","cache-identities.json")
    for name in host_files:
        p=HOST_EVIDENCE/name
        if p.exists() or p.is_symlink(): shutil.copyfile(regular(p,HOST_EVIDENCE),upload/("host-"+name))
    for name in ("run.log","baseline-summary.json","activation-summary.json"):
        p=OUT/name
        if p.exists() or p.is_symlink():shutil.copyfile(regular(p,OUT),upload/name)
    reportroot=OUT/"stryker"
    if reportroot.exists():
        check(not reportroot.is_symlink(),"Report root is a symlink")
        for name in ("mutation-report.json","mutation-report.html"):
            found=list(reportroot.rglob(name))
            check(len(found)<=1,"Multiple unexpected report files")
            if found:shutil.copyfile(regular(found[0],OUT),upload/name)
        logs=list(reportroot.rglob("log-*.txt"))
        check(len(logs)<=2,"Unexpected diagnostic log count")
        for i,p in enumerate(sorted(logs)):
            check(p.parent.name=="logs" and re.fullmatch(r"log-[0-9]{8}(?:_[0-9]+)?\.txt",p.name),"Unexpected diagnostic log path")
            shutil.copyfile(regular(p,OUT),upload/("diagnostic-"+str(i)+".txt"))
    manifest={p.name:sha(p) for p in sorted(upload.iterdir()) if p.is_file()}
    (upload/"artifact-sha256.json").write_text(json.dumps(manifest,indent=2))
{"prepare":prepare,"audit":audit,"baseline":baseline,"verify":verify,"collect":collect}[sys.argv[1]]()
