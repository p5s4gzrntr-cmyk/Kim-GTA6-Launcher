"""Build, extract and verify the portable Kim launcher (Python 3, Windows x64)."""
import argparse
import hashlib
import json
import mmap
import os
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
LOCK = ROOT / "components.lock.json"
RELEASES = json.loads((ROOT / "projects-upstream.json").read_text("utf-8"))
MOD = json.loads((ROOT / "furrvi-upstream.json").read_text("utf-8"))
SHARED = {"dxc","crt","licenses","offline","FurrVI","sources"}
COMPILED = ["Launcher","Hardware","Runtime","GameLocation","CrashReport","ViperCopy","DataLocation",
            "NativePanels","DarnerPicture","FurrMenu","ReleaseChecks","SaveLibrary","OfflineRuntimes"]

def sha(file):
    with Path(file).open("rb") as stream:
        digest = hashlib.sha256()
        for block in iter(lambda: stream.read(1024*1024), b""):
            digest.update(block)
        return digest.hexdigest()

def check_components(folder):
    if {p.name for p in folder.iterdir() if p.is_dir()} != set(RELEASES)|SHARED:
        raise ValueError("Unexpected component directories")
    for project, pin in RELEASES.items():
        if sha(folder/project/pin["exe"]) != pin["exe_sha256"] or sha(folder/"sources"/(project+"-upstream.zip")) != pin["source_sha256"]:
            raise ValueError(project+" differs from the pinned release")
    if sha(folder/"sources/FurrVI-source.zip") != MOD["source_sha256"]:
        raise ValueError("FurrVI corresponding source differs from the pin")
    for name, value in MOD["files"].items():
        if sha(folder/"FurrVI"/name) != value: raise ValueError("FurrVI "+name)
    with zipfile.ZipFile(folder/"sources/FurrVI-source.zip") as src:
        movie=src.read("viper/crates/viper/menu/menu.gfx")
        labels=src.read("viper/crates/viper/menu/Words.hx").decode()
        if movie not in (folder/"FurrVI/viper_trainer.dll").read_bytes() or not all(w in labels for w in ["切换模型","曼迪","恢复原角色"]):
            raise ValueError("Chinese menu not embedded")
    shared=json.loads((ROOT/"offline-components.json").read_text("utf-8"))["files"]
    actual={f.relative_to(folder).as_posix():sha(f) for name in ("offline","crt","dxc","licenses") for f in (folder/name).rglob("*") if f.is_file()}
    if actual!=shared: raise ValueError("Offline runtime files differ from the pinned set")
    if any(f.suffix.lower()==".viper" or f.name.lower() in {"game_scarlett_master.exe","session.json","host.log"} for f in folder.rglob("*")):
        raise ValueError("User data in components")

def pack(folder, output):
    if folder==output or folder in output.parents: raise ValueError("Write archive outside its inputs")
    check_components(folder)
    files=sorted((p.relative_to(folder).as_posix(),p) for p in folder.rglob("*") if p.is_file() and p.name!="files.sha256")
    manifest="".join(sha(p)+"  "+n+"\n" for n,p in files).encode("utf8")
    output.parent.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(output,"w") as archive:
        for name,p in files:
            info=zipfile.ZipInfo(name,(2000,1,1,0,0,0))
            info.compress_type=zipfile.ZIP_STORED if p.suffix.lower()==".zip" else zipfile.ZIP_DEFLATED
            with p.open("rb") as src,archive.open(info,"w") as dest:shutil.copyfileobj(src,dest,1024*1024)
        archive.writestr(zipfile.ZipInfo("files.sha256",(2000,1,1,0,0,0)),manifest)
    LOCK.write_text(json.dumps({"sha256":sha(output),"bytes":output.stat().st_size,
        "manifest_id":hashlib.sha256(manifest).hexdigest()[:24]},indent=2)+"\n","utf-8")

def extract(exe, output, lock):
    with exe.open("rb") as stream,mmap.mmap(stream.fileno(),0,access=mmap.ACCESS_READ) as image:
        end=len(image)
        while True:
            offset=image.rfind(b"PK\x05\x06",0,end)
            if offset<0:raise ValueError("Verified payload not found")
            end=offset
            if offset+22>len(image):continue
            stop=offset+22+struct.unpack_from("<H",image,offset+20)[0]
            start=stop-lock["bytes"]
            if start<0 or stop>len(image) or image[start:start+4]!=b"PK\x03\x04":continue
            with memoryview(image)[start:stop] as data:
                if hashlib.sha256(data).hexdigest()!=lock["sha256"]:continue
                output.parent.mkdir(parents=True,exist_ok=True)
                with output.open("xb") as out:out.write(data)
                return

def build(component,output,lock):
    if sha(component)!=lock["sha256"]:raise ValueError("Wrong component ZIP")
    csc=Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    manifest=ROOT/"src/app.manifest"
    identity=ET.parse(manifest).find("{urn:schemas-microsoft-com:asm.v1}assemblyIdentity")
    version=identity.get("version")
    tag="v"+version.removesuffix(".0")
    if output is None or output.is_dir():
        output=(output or ROOT/"dist")/("Kim-GTA6启动器-"+tag+".exe")
    output.parent.mkdir(parents=True,exist_ok=True)
    parent = str(output.parent.resolve())
    extended = "//?/UNC/" + parent[2:] if parent.startswith(chr(92)*2) else "//?/" + parent
    with tempfile.TemporaryDirectory(dir=extended.replace("/", chr(92))) as td:
        work=output.parent/Path(td).name;out=work/"Kim-GTA6.exe"; metadata=work/"Build.cs"
        releases=",\n".join("new RuntimeRelease("+", ".join(json.dumps(v) for v in (k,p["release"],p["commit"]))+")" for k,p in RELEASES.items())
        metadata.write_text('[assembly:System.Reflection.AssemblyVersion("'+version+'")]\ninternal static class Build{internal const string VersionTag="'+tag+'"; internal const string Id="'+lock["manifest_id"]+'";internal static readonly RuntimeRelease[] Releases={'+releases+'};}\n',"utf-8")
        cmd=[str(csc),"/nologo","/target:winexe","/platform:x64","/optimize+","/codepage:65001","/utf8output",
             "/out:"+str(out),"/win32icon:"+str(ROOT/"assets/kim.ico"),"/win32manifest:"+str(manifest),
             "/resource:"+str(component)+",payload.zip",
             *["/r:"+s+".dll" for s in ["System.IO.Compression","System.Windows.Forms","System.Web.Extensions","System.Drawing","System.Net.Http","System.Runtime.Serialization"]]]
        group=(ROOT/"src/Community.cs").is_file()
        if group:
            cmd.extend(["/define:KIM_GROUP",str(ROOT/"src/Community.cs")])
            for asset in ["wechat.png","alipay.png","group.png","douyin.png","group-fans.jpg"]:
                cmd.append("/resource:"+str(ROOT/"assets"/asset)+",kim."+asset)
        subprocess.run([*cmd,*[str(ROOT/"src"/(n+".cs")) for n in COMPILED],str(metadata)],check=True)
        report=work/"report.txt"
        process=subprocess.run([str(out),"--verify",str(work/"data"),str(report)],timeout=300)
        if process.returncode or not report.exists():raise ValueError(report.read_text("utf-8-sig") if report.exists() else "Unable to run release verification")
        print(report.read_text("utf-8-sig"),flush=True)
        tests=work/"SaveTests.exe"
        subprocess.run([str(csc),"/nologo","/codepage:65001","/out:"+str(tests),str(ROOT/"src/SaveLibrary.cs"),str(ROOT/"tests/SaveLibraryTests.cs")],check=True)
        subprocess.run([str(tests),str(work)],check=True,timeout=90)
        extracted=work/"embedded.zip";extract(out,extracted,lock)
        os.replace(out,output)
    print("Verified",output,sha(output),flush=True)

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    sub=ap.add_subparsers(dest="action",required=True)
    for act in ("pack","build","extract"):
        sp=sub.add_parser(act);sp.add_argument("source",type=Path);sp.add_argument("dest",type=Path,nargs="?" if act=="build" else None)
    args=ap.parse_args();source=args.source.resolve();dest=args.dest.resolve() if args.dest else None
    if args.action=="pack":pack(source,dest)
    else:
        lock=json.loads(LOCK.read_text("utf-8"))
        if args.action=="build":build(source,dest,lock)
        else:extract(source,dest,lock)
if __name__=="__main__":main()
