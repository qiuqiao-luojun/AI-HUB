"""Publish AI-HUB-DJI only to the approved public repository qiuqiao-luojun/AI-HUB."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from urllib.error import HTTPError
from urllib.request import Request, build_opener, HTTPRedirectHandler
import zipfile

ROOT = Path(__file__).resolve().parents[1]
NAME = "AI-HUB-DJI"
OUT = ROOT.parent / "outputs"
HISTORY = json.loads((ROOT / "scripts/history.json").read_text("utf8"))
VERSION = re.compile(r"v[0-9]+\.[0-9]+\.[0-9]+")
SECRETS = re.compile(rb"sk-[a-zA-Z0-9_-]{16,}|github_pat_[\w]{20,}|gh[pousr]_[A-Za-z0-9]{20,}|-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----|(?i:(?:api[_-]?key|password|client_secret)[\"']?\s*[:=]\s*[\"'][A-Za-z0-9_./+=-]{12,}[\"'])")


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args]).decode("utf8").strip()


def digest(path):
    with path.open("rb") as f:
        h = hashlib.sha256()
        for part in iter(lambda: f.read(1024 * 1024), b""):
            h.update(part)
        return h.hexdigest()


def scan_path(name, data):
    parts = name.lower().replace("\\", "/").split("/")
    require(not set(parts).intersection({"", "..", ".local", ".git", ".vs", "private", "secrets", "credentials"})
            and not parts[-1].startswith(".env")
            and not parts[-1].endswith((".log", ".db", ".sqlite", ".sqlite3", ".pfx", ".key", ".pem", ".user", ".dmp")),
            "Excluded path: " + name)
    if data is not None:
        require(not SECRETS.search(data), "Possible credential: " + name)


def audit():
    require(git("branch", "--show-current") == "main", "Publish from main only")
    require(not git("status", "--porcelain", "--untracked-files=no"), "Commit tracked changes first")
    for tag, record in HISTORY.items():
        require(git("rev-parse", "refs/tags/" + tag) == record["commit"], "Unexpected tag " + tag)
    # Inspect all new Git blobs, including content removed in a later commit.
    objects = git("rev-list", "--objects", "main", "^" + HISTORY["v0.1.2"]["commit"])
    blobs = {}
    for line in objects.splitlines():
        oid, _, name = line.partition(" ")
        if name:
            blobs[oid] = name
    if blobs:
        data = subprocess.check_output(["git", "-C", str(ROOT), "cat-file", "--batch"],
                                       input=("\n".join(blobs)+"\n").encode("ascii"))
        pos = 0
        for oid, name in blobs.items():
            end = data.index(b"\n", pos)
            _, kind, length = data[pos:end].split()
            pos = end + 1
            if kind == b"blob":
                require(int(length) < 10*1024*1024 and not name.lower().endswith((".exe",".dll",".zip",".nupkg",".gguf")),
                        "Do not commit binaries: " + name)
                scan_path(name, data[pos:pos+int(length)])
            pos += int(length) + 1


def check_assets(tag, files):
    for name, expected in files.items():
        require(Path(name).name == name and re.fullmatch(r"AI-HUB-DJI-[a-zA-Z0-9.-]+\.(zip|png)", name), "Invalid file name")
        path = OUT / name
        require(path.is_file() and digest(path) == expected, "Missing or changed file: " + name)
        if name.endswith(".zip"):
            with zipfile.ZipFile(path) as z:
                require(z.testzip() is None, "Invalid ZIP: " + name)
                for member in z.namelist():
                    if member.endswith("/"):
                        continue
                    scan_path(member, z.read(member) if member.lower().endswith((".cs",".md",".json",".config",".txt",".xml",".ps1",".py",".yml",".axaml")) else None)
    print("Verified", tag, len(files), "assets", flush=True)


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


class GitHub:
    def __init__(self):
        # Check connectivity before requesting a user sign-in.
        with build_opener(NoRedirect).open(Request("https://api.github.com/", headers={"User-Agent": NAME}),timeout=12) as probe:
            require(probe.status==200, "Cannot reach GitHub")
        # Use the installed Git Credential Manager. Keep its response in memory.
        proc = subprocess.run(["git","credential-manager","get"], cwd=ROOT,
                              input=b"protocol=https\nhost=github.com\n\n", stdout=subprocess.PIPE, check=True)
        token = next((x[9:] for x in proc.stdout.splitlines() if x.startswith(b"password=")), b"")
        require(token, "Sign into GitHub using Git Credential Manager")
        self.auth = "Bearer " + token.decode("ascii")
        self.opener = build_opener(NoRedirect)
        self.owner = self.call("/user")["login"]
        require(re.fullmatch(r"[A-Za-z0-9-]+", self.owner), "Invalid GitHub login")
        require(self.owner.lower()=="qiuqiao-luojun", "Sign in as qiuqiao-luojun")
        self.repo = "qiuqiao-luojun/AI-HUB"
        self.base = "/repos/" + self.repo
        self.url = "https://github.com/" + self.repo + ".git"

    def call(self, route, method="GET", body=None, optional=False):
        file = isinstance(body, Path)
        root = "https://uploads.github.com" if file else "https://api.github.com"
        headers = {"User-Agent":NAME, "Accept":"application/vnd.github+json","Authorization":self.auth}
        data = None
        if file:
            headers["Content-Type"] = "application/zip" if body.suffix == ".zip" else "image/png"
            data = body.read_bytes()
        elif body is not None:
            data = json.dumps(body).encode()
            headers["Content-Type"] = "application/json"
        try:
            with self.opener.open(Request(root+route,data,headers,method=method), timeout=240) as r:
                return json.load(r)
        except HTTPError as e:
            if e.code == 404 and optional:
                return None
            raise RuntimeError(f"GitHub HTTP {e.code} {route}") from None

    def ensure_target(self):
        repo = self.call(self.base)
        require(repo and repo["full_name"].lower()=="qiuqiao-luojun/ai-hub" and repo["private"] is False
                and not repo.get("fork") and repo.get("permissions",{}).get("push"), "Wrong repository, visibility or permissions")
        return repo

    def push(self, tags):
        print("Checking", self.repo, flush=True)
        remotes = git("remote").splitlines()
        if "origin" in remotes:
            for flag in ([],["--push"]):
                require(git("remote","get-url",*flag,"--all","origin").lower()==self.url.lower(), "Origin mismatch")
        require(git("ls-remote","--get-url",self.url).lower()==self.url.lower(),"Unexpected URL rewrite")
        repo = self.ensure_target()
        refs = {r.split()[1]:r.split()[0] for r in git("ls-remote","--refs",self.url).splitlines()}
        if refs:
            require(repo["default_branch"] == "main" and "refs/heads/main" in refs, "Existing repository has another default branch")
            require(refs["refs/heads/main"] in git("rev-list","main").splitlines(), "Unrelated or newer repository. Nothing overwritten.")
        for tag in tags:
            ref = "refs/tags/" + tag
            require(ref not in refs or refs[ref]==git("rev-parse",ref), "Existing tag differs: " + tag)
        if "origin" not in remotes:
            git("remote","add","origin",self.url)
        targets = ["refs/heads/main"] + ["refs/tags/"+t for t in tags]
        self.ensure_target()
        git("-c","http.followRedirects=false","push","--atomic","origin",*[t+":"+t for t in targets])
        remote = {r.split()[1]:r.split()[0] for r in git("ls-remote","--refs",self.url,*targets).splitlines()}
        for ref in targets:
            require(remote.get(ref)==git("rev-parse",ref),"Push verification failed: "+ref)

    def release(self, tag, files, latest):
        self.ensure_target()
        base = self.base + "/releases"
        release = self.call(base+"/tags/"+tag,optional=True)
        if release is None:
            release = next((r for r in self.call(base+"?per_page=100") if r["tag_name"]==tag and r["draft"]),None)
        if release is None:
            release = self.call(base,"POST",{"tag_name":tag,"name":NAME+" "+tag,"draft":True,
                "prerelease":tag.startswith(("prototype","starter")),
                "body":git("log","-1","--format=%s",tag)+"\n\n"+"\n".join(f"- {n} SHA-256: {h}" for n,h in files.items())})
        rid = base+"/"+str(release["id"])
        assets = {a["name"]:a for a in release["assets"]}
        for name, sha in files.items():
            file = OUT/name
            if name not in assets:
                require(digest(file)==sha, "File changed during upload")
                print("Uploading", name, flush=True)
                assets[name] = self.call(rid+"/assets?name="+name,"POST",file)
            a = assets[name]
            require(a["state"]=="uploaded" and a["size"]==file.stat().st_size and a.get("digest")=="sha256:"+sha,
                    "Asset conflict or missing server checksum: "+name)
        if release["draft"]:
            self.call(rid,"PATCH",{"draft":False,"make_latest":"true" if latest else "false"})
        saved = self.call(base+"/tags/"+tag)
        require(not saved["draft"] and all(any(a["name"]==n and a.get("digest")=="sha256:"+h for a in saved["assets"]) for n,h in files.items()), "Release verification failed")
        print(saved["html_url"],flush=True)


def main():
    p=argparse.ArgumentParser()
    p.add_argument("--check",action="store_true",help="offline checks only")
    p.add_argument("--new",action="store_true",help="build and publish the current version")
    options=p.parse_args()
    audit()
    if options.new:
        from build_release import build
        tag, files=build(ROOT, OUT, git)
        require(VERSION.fullmatch(tag) and tag not in HISTORY, "Use a new version")
        check_assets(tag,files)
        if options.check:
            return
        if tag not in git("tag","--list").splitlines():
            git("tag",tag,"HEAD")
        require(git("rev-parse",tag)==git("rev-parse","HEAD"),"Version already used")
        audit()
        plans={tag:files}
    else:
        plans={tag:r["files"] for tag,r in HISTORY.items()}
        for tag,files in plans.items():
            check_assets(tag,files)
        if options.check:
            return
    client=GitHub()
    client.push(list(dict.fromkeys([*HISTORY,*plans])))
    for tag,files in plans.items():
        client.release(tag,files,tag==list(plans)[-1])
    print("Verified https://github.com/"+client.repo+"/releases")


if __name__ == "__main__":
    try:
        main()
    except (OSError, RuntimeError, subprocess.CalledProcessError, zipfile.BadZipFile) as e:
        print("STOP:",e,file=sys.stderr)
        sys.exit(1)
