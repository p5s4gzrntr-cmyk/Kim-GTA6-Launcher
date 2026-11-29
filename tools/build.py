"""Pack, extract or rebuild a Kim launcher. Python 3 standard library only."""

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
import zipfile

ROOT = Path(__file__).resolve().parents[1]
LOCK = ROOT / "components.lock.json"
PROJECTS = ("VIctory-NVIDIA", "Kelvaroq", "DexNom", "Uilian", "hyphennn",
            "VIctory", "XCL", "El1xr", "cool_fox", "Belobug")


def sha(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def pack(folder, output):
    if output == folder or folder in output.parents:
        raise ValueError("Choose an output outside the component directory")
    files = sorted((path.relative_to(folder).as_posix(), path)
                   for path in folder.rglob("*") if path.is_file())
    names = {name for name, _ in files}
    for project in PROJECTS:
        if "sources/" + project + ".zip" not in names:
            raise ValueError("Missing corresponding source for " + project)
    files = [(name, path) for name, path in files if name != "files.sha256"]
    manifest = "".join(sha(path) + "  " + name + "\n" for name, path in files).encode()
    output.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(output, "w") as archive:
        for name, path in files:
            entry = zipfile.ZipInfo(name, (2000, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_STORED if name.endswith(".zip") else zipfile.ZIP_DEFLATED
            with path.open("rb") as source, archive.open(entry, "w") as target:
                shutil.copyfileobj(source, target, 1024 * 1024)
        archive.writestr(zipfile.ZipInfo("files.sha256", (2000, 1, 1, 0, 0, 0)), manifest)
    lock = {"sha256": sha(output), "bytes": output.stat().st_size,
            "manifest_id": hashlib.sha256(manifest).hexdigest()[:24]}
    LOCK.write_text(json.dumps(lock, indent=2) + "\n", encoding="utf-8")


def extract(exe, output, lock):
    # The .NET PE resource contains a complete ZIP, followed by the Windows icon.
    # Locate its end record and use the pinned length and SHA-256 to identify it.
    with exe.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as image:
        end = len(image)
        while True:
            record = image.rfind(b"PK\x05\x06", 0, end)
            if record < 0:
                raise ValueError("No component ZIP matching this checkout in " + str(exe))
            end = record
            if record + 22 > len(image):
                continue
            stop = record + 22 + struct.unpack_from("<H", image, record + 20)[0]
            start = stop - lock["bytes"]
            if start < 0 or stop > len(image) or image[start:start + 4] != b"PK\x03\x04":
                continue
            with memoryview(image)[start:stop] as data:
                if hashlib.sha256(data).hexdigest() != lock["sha256"]:
                    continue
                output.parent.mkdir(parents=True, exist_ok=True)
                with output.open("xb") as target:
                    target.write(data)
                return


def verify(exe, temp, csc, lock):
    home = temp / "test-profile"
    report = temp / "launch-plans.txt"
    subprocess.run([str(exe), "--verify", str(home), str(report)], check=True, timeout=300)
    if len(report.read_text(encoding="utf-8-sig").splitlines()) != 32:
        raise ValueError("Expected 29 launch plans and three hardware fields")
    unpacked = home / "versions" / lock["manifest_id"]
    env = os.environ.copy()
    env["PATH"] = os.pathsep.join(map(str, [unpacked / "crt", unpacked / "XCL",
                                           Path(os.environ["WINDIR"]) / "System32"]))
    for project in PROJECTS:
        name = {"Kelvaroq": "kelvaroq.exe", "XCL": "xcl.exe"}.get(project, "victory.exe")
        engine = unpacked / project / name
        run = subprocess.run([str(engine), "--help"], env=env, cwd=engine.parent,
                             capture_output=True, check=True, timeout=45)
        if len(run.stdout + run.stderr) < 50:
            raise ValueError(project + " returned no help")
    shader = temp / "smoke.hlsl"
    result = temp / "smoke.dxil"
    shader.write_text("float4 main() : SV_Target { return float4(1,0,0,1); }", encoding="ascii")
    subprocess.run([str(unpacked / "XCL/dxc.exe"), "-E", "main", "-T", "ps_6_6",
                    "-Fo", str(result), str(shader)], cwd=temp, env=env, check=True)
    if result.read_bytes()[:4] != b"DXBC":
        raise ValueError("Invalid DXIL")
    test = temp / "SaveTests.exe"
    subprocess.run([str(csc), "/nologo", "/codepage:65001", "/out:" + str(test),
                    str(ROOT / "src/SaveLibrary.cs"), str(ROOT / "tests/SaveLibraryTests.cs")], check=True)
    subprocess.run([str(test), str(temp)], check=True, timeout=90)


def build(component, output, lock):
    if os.name != "nt":
        raise SystemExit("Building the Windows launcher requires Windows x64")
    if sha(component) != lock["sha256"]:
        raise ValueError("Component SHA-256 differs from components.lock.json")
    origin = json.loads((ROOT / "nvidia-upstream.json").read_text(encoding="utf-8"))
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    output.parent.mkdir(parents=True, exist_ok=True)
    # The legacy save tree can exceed MAX_PATH even when the build path is short.
    parent = str(output.parent)
    extended = "\\\\?\\UNC\\" + parent[2:] if parent.startswith("\\\\") else "\\\\?\\" + parent
    with tempfile.TemporaryDirectory(dir=extended) as name:
        temp = output.parent / Path(name).name
        metadata = temp / "Build.cs"
        metadata.write_text('internal static class Build { internal const string Id="%s", '
                            'NvidiaTag="%s", NvidiaCommit="%s"; }' %
                            (lock["manifest_id"], origin["release"], origin["commit"]), encoding="utf-8")
        binary = temp / "Kim-GTA6-Launcher.exe"
        src = ROOT / "src"
        subprocess.run([str(csc), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
                        "/codepage:65001", "/utf8output", "/out:" + str(binary),
                        "/win32icon:" + str(ROOT / "assets/kim.ico"),
                        "/win32manifest:" + str(src / "app.manifest"),
                        "/resource:" + str(component) + ",payload.zip",
                        "/r:System.IO.Compression.dll", "/r:System.Windows.Forms.dll",
                        "/r:System.Drawing.dll", *map(str, sorted(src.glob("*.cs"))), str(metadata)], check=True)
        verify(binary, temp, csc, lock)
        os.replace(binary, output)
    print("Verified", output.name, sha(output))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    for action, first, last in [("extract", "release_exe", "component_zip"),
                                ("build", "component_zip", "output_exe"),
                                ("pack", "component_directory", "output_zip")]:
        command = commands.add_parser(action)
        command.add_argument(first, type=Path)
        command.add_argument(last, type=Path)
    args = parser.parse_args()
    if args.command == "pack":
        pack(args.component_directory.resolve(), args.output_zip.resolve())
    else:
        lock = json.loads(LOCK.read_text(encoding="utf-8"))
        if args.command == "extract":
            extract(args.release_exe.resolve(), args.component_zip.resolve(), lock)
        else:
            build(args.component_zip.resolve(), args.output_exe.resolve(), lock)


if __name__ == "__main__":
    main()
