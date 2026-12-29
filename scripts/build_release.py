"""Build a versioned Windows archive from a clean checkout and the approved offline feed."""
from pathlib import Path
import hashlib
import os
import re
import subprocess
import tempfile
from xml.etree import ElementTree
from zipfile import ZipFile, ZIP_DEFLATED


def save_new(temp, destination):
    if destination.exists():
        if hashlib.sha256(temp.read_bytes()).digest()!=hashlib.sha256(destination.read_bytes()).digest():
            raise RuntimeError("Conflicting local release: "+destination.name)
    else:
        temp.rename(destination)


def build(root, out, git):
    version = ElementTree.parse(root/"Directory.Build.props").findtext(".//VersionPrefix")
    if not version or not re.fullmatch(r"\d+\.\d+\.\d+",version):
        raise RuntimeError("Expected VersionPrefix x.y.z")
    tag = "v"+version
    if tuple(map(int,version.split("."))) <= (0,1,2):
        raise RuntimeError("Increment VersionPrefix beyond 0.1.2 and commit the release first")
    if tag in git("tag","--list").splitlines() and git("rev-parse",tag)!=git("rev-parse","HEAD"):
        raise RuntimeError("This tag already points to a different revision")
    out.mkdir(exist_ok=True)
    stem="AI-HUB-DJI-"+tag
    win=out/(stem+"-Win-x64.zip")
    source=out/(stem+"-Source.zip")
    revision=git("rev-parse","HEAD")
    marker=out/(stem+".commit")
    if marker.exists():
        if marker.read_text().strip()!=revision or not source.exists() or not win.exists():
            raise RuntimeError("Existing local release does not match this commit")
        return tag,{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (win,source)}
    feed=root/"offline/packages"
    if not any(feed.glob("*.nupkg")):
        raise RuntimeError("Restore the approved offline/packages feed first")
    sdk=Path.home()/".dotnet/dotnet.exe"
    cli=str(sdk) if sdk.exists() else "dotnet"
    with tempfile.TemporaryDirectory(dir=out,prefix="hub-build-") as td:
        temp=Path(td)
        tree=temp/"tree"
        src=temp/source.name
        git("archive","--format=zip","--prefix=Source/","--output="+str(src),revision)
        with ZipFile(src) as z:
            z.extractall(tree)
        work=tree/"Source"
        env=dict(os.environ,DOTNET_CLI_HOME=str(root/".local/home"),NUGET_PACKAGES=str(root/".local/packages"),
                 DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="1",
                 DOTNET_ADD_GLOBAL_TOOLS_TO_PATH="0",DOTNET_GENERATE_ASPNET_CERTIFICATE="false")
        def run(*args):
            subprocess.run([cli,*args],cwd=work,env=env,check=True)
        run("restore","AI-HUB-DJI.sln","--locked-mode","--source",str(feed),"-m:1")
        run("build","AI-HUB-DJI.sln","--no-restore","-m:1","--disable-build-servers","-p:UseSharedCompilation=false")
        for test in ("Hub.Checks","Hub.Integration"):
            run(str(Path("tests")/test/"bin/Debug/net10.0"/(test+".dll")))
        runtime=work/"src/Hub.Desktop/bin/Debug/net10.0"
        if not (runtime/"Hub.Desktop.exe").is_file() or not list((runtime/"_dotnet").glob("shared/Microsoft.NETCore.App/*/coreclr.dll")):
            raise RuntimeError("Expected Windows x64 EXE and private .NET runtime")
        with ZipFile(temp/win.name,"x",compression=ZIP_DEFLATED,compresslevel=5) as z:
            for item in sorted(runtime.rglob("*")):
                if not item.is_file() or item.suffix==".pdb":
                    continue
                name=item.relative_to(runtime).as_posix()
                if name.startswith("runtimes/") and not name.startswith(("runtimes/win-x64/","runtimes/win/")):
                    continue
                z.write(item,"AI-HUB-DJI/"+name)
            for path in (work/"README.md",work/"docs/Installation.md",work/"scripts/New-ApprovedPackage.ps1"):
                z.write(path,"AI-HUB-DJI/"+("" if path.name=="README.md" else "admin/")+path.name)
            for pkg in sorted(feed.glob("*.nupkg")):
                with ZipFile(pkg) as package:
                    for name in package.namelist():
                        if name.lower().startswith(("license","notice","thirdpartynotices")) and "/" not in name:
                            z.writestr("AI-HUB-DJI/notices/"+pkg.stem+"/"+name,package.read(name))
            z.writestr("AI-HUB-DJI/notices/packages.txt","\n".join(sorted(f.name for f in feed.glob("*.nupkg"))))
        if git("rev-parse","HEAD")!=revision:
            raise RuntimeError("HEAD changed during build")
        save_new(src,source)
        save_new(temp/win.name,win)
        marker.write_text(revision,encoding="ascii")
    return tag,{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (win,source)}
