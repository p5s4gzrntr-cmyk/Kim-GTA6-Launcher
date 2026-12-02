"""Pack, extract or rebuild a Kim launcher. Python 3 standard library only."""

import argparse
import hashlib
import json
import mmap
import os
from pathlib import Path
import shutil
import struct
import sys
import subprocess
import tempfile
import zipfile

import amd_panel
import radeon_presets
import nvidia_projects

ROOT = Path(__file__).resolve().parents[1]
LOCK = ROOT / "components.lock.json"
MANDY_SOURCE = "ProjectMandy-v0.1.0-preview.1-source.zip"
MANDY_SHA256 = "9d86005243323f1663410c8f91b6eb736c75c50bf5bdd7755e87bfe615b40a24"
RADEON = json.loads((ROOT / "radeon-projects.json").read_text(encoding="utf-8"))
NVIDIA = json.loads((ROOT / "nvidia-upstream.json").read_text(encoding="utf-8"))
EXTRA_NVIDIA = NVIDIA.pop("additional_releases", {})
NVIDIA_RELEASES = {**EXTRA_NVIDIA, "VIctory-NVIDIA": NVIDIA}
AMD_PROJECT = "VIctory-AMD"
AMD = json.loads((ROOT / "amd-upstream.json").read_text(encoding="utf-8"))
FOXHOUND = json.loads((ROOT / "foxhound-upstream.json").read_text(encoding="utf-8"))
EXTRA_PROJECTS = json.loads((ROOT / "extra-projects.json").read_text(encoding="utf-8"))
RELEASES = {**NVIDIA_RELEASES, "Foxhound": FOXHOUND, **EXTRA_PROJECTS, **RADEON, AMD_PROJECT: AMD}
PROJECTS = tuple(RELEASES)
SHARED_COMPONENTS = {"crt", "dxc", "licenses", "VIper", "sources"}
MOD_SOURCES = {"VIper-0.2.8.zip", "VIper-PortPilot.zip"}


def sha(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def verify_amd(folder):
    runtime = folder / AMD_PROJECT
    hashes = {**AMD["files"], "kim-defaults.ini": AMD["defaults_sha256"]}
    names = {f.relative_to(runtime).as_posix() for f in runtime.rglob("*") if f.is_file()}
    if names != set(hashes):
        raise ValueError(f"AMD release files differ: {sorted(names ^ set(hashes))}")
    for name, digest in hashes.items():
        if sha(runtime / name) != digest:
            raise ValueError(f"AMD hash mismatch: {name}")
    if sha(folder / "sources" / (AMD_PROJECT + "-upstream.zip")) != AMD["source_sha256"]:
        raise ValueError("AMD source differs from the pinned upstream commit")


def verify_foxhound(folder):
    runtime = folder / "Foxhound"
    files = {p.relative_to(runtime).as_posix(): sha(p) for p in runtime.rglob("*") if p.is_file()}
    if files != FOXHOUND["files"]:
        raise ValueError("Foxhound files differ from the official Windows release")
    if sha(folder / "sources/Foxhound-upstream.zip") != FOXHOUND["source_sha256"]:
        raise ValueError("Foxhound source differs from its pinned commit")


def pack(folder, output):
    if output == folder or folder in output.parents:
        raise ValueError("Choose an output outside the component directory")
    radeon_presets.verify(folder, RADEON, sha, create=True)
    nvidia_projects.verify(folder, EXTRA_PROJECTS, sha, create=True)
    if sha(folder / "sources" / MANDY_SOURCE) != MANDY_SHA256:
        raise ValueError("Project Mandy preview source differs from its pin")
    files = sorted((path.relative_to(folder).as_posix(), path)
                   for path in folder.rglob("*") if path.is_file())
    names = {name for name, _ in files}
    extra_roots = {name.split("/", 1)[0] for name in names} - SHARED_COMPONENTS - set(PROJECTS) - {"files.sha256"}
    if extra_roots:
        raise ValueError(f"Unexpected project payload: {sorted(extra_roots)}")
    verify_amd(folder)
    verify_foxhound(folder)
    if any("buns" in name.lower() for name in names):
        raise ValueError("The retired Buns package must not be distributed")
    required_sources = MOD_SOURCES | {MANDY_SOURCE} | {project + "-upstream.zip" for project in [AMD_PROJECT, "Foxhound", *EXTRA_PROJECTS, *RADEON]}
    for project in NVIDIA_RELEASES:
        required_sources.update((project + ".zip", project + "-upstream.zip"))
    sources = {name[8:] for name in names if name.startswith("sources/") and name.endswith(".zip")}
    if sources != required_sources:
        raise ValueError(f"Unexpected or missing corresponding source: {sorted(sources ^ required_sources)}")
    for project in NVIDIA_RELEASES:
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
    plans = report.read_text(encoding="utf-8-sig").splitlines()[3:]
    modes = {project: ["Off", "ScriptHook", "VIper"] for project in NVIDIA_RELEASES}
    for project in [AMD_PROJECT, "Foxhound", *EXTRA_PROJECTS, *RADEON]:
        modes[project] = ["Off", "VIper"]
    expected = {f"{project} mod={mode}" for project, supported in modes.items() for mode in supported}
    actual = {" ".join(line.split()[:2]) for line in plans}
    if actual != expected or len(plans) != len(expected):
        raise ValueError(f"Launch plans disagree with the catalogue: {actual ^ expected}")
    unpacked = home / "versions" / lock["manifest_id"]
    env = os.environ.copy()
    env["PATH"] = os.pathsep.join(map(str, [unpacked / "crt", unpacked / "dxc",
                                           Path(os.environ["WINDIR"]) / "System32"]))
    radeon_presets.verify(unpacked, RADEON, sha)
    for project in PROJECTS:
        engine = unpacked / project / ("jaxe.exe" if project == AMD_PROJECT else RADEON.get(project, {}).get("runner", "victory.exe"))
        run = subprocess.run([str(engine), "--help"], env=env, cwd=engine.parent,
                             capture_output=True, check=True, timeout=45)
        if len(run.stdout + run.stderr) < 50:
            raise ValueError(project + " returned no help")
        if project in RADEON or project in EXTRA_PROJECTS or project == "Foxhound":
            args = subprocess.run([str(engine), "run", "--help"], env=env, cwd=engine.parent,
                                  capture_output=True, check=True, timeout=45)
            if not all(arg in args.stdout + args.stderr for arg in (b"--execute", b"--console")):
                raise ValueError(f"{project} is missing a required run option")
    # Exercise the shipped official Mandy interface without starting, configuring, or attaching to a title.
    mandy_entry = home / "addons" / "ProjectMandy" / MANDY_SHA256[:24] / "tools/project_mandy.py"
    if sys.version_info >= (3, 10):
        result = subprocess.run([sys.executable, "-E", "-B", str(mandy_entry), "launch", "--help"],
                                capture_output=True, check=True, timeout=30)
        if b"--profile" not in result.stdout or b"--experimental" not in result.stdout:
            raise ValueError("Unexpected Project Mandy preview launch interface")
    verify_amd(unpacked)
    verify_foxhound(unpacked)
    nvidia_projects.verify(unpacked, EXTRA_PROJECTS, sha)
    amd_runner = unpacked / AMD_PROJECT / "jaxe.exe"
    for command, option in [("run", "--execute"), ("shaders", "--jobs"), ("warm", "--jobs")]:
        cli = subprocess.run([str(amd_runner), command, "--help"], env=env, cwd=amd_runner.parent,
                             capture_output=True, check=True, timeout=45)
        if option.encode() not in cli.stdout + cli.stderr:
            raise ValueError(f"Unexpected AMD CLI for {command}")
    for project, release in NVIDIA_RELEASES.items():
        nvidia = unpacked / project
        if sha(nvidia / "victory.exe") != release["official_exe_sha256"]:
            raise ValueError(f"{project} does not contain the pinned official runner")
        upstream = unpacked / "sources" / (project + "-upstream.zip")
        if sha(upstream) != release["source_sha256"]:
            raise ValueError(f"{project} upstream source archive differs from its pin")
        trainer_host = nvidia / "victory-trainer.exe"
        if sha(trainer_host) != release["trainer_exe_sha256"]:
            raise ValueError(f"{project} does not contain its own trainer build")
        subprocess.run([str(trainer_host), "--help"], env=env, cwd=nvidia,
                       capture_output=True, check=True, timeout=45)
        host = trainer_host.read_bytes()
        if b"PORTPILOT_SHVI" not in host or b"VICTORY_PORTPILOT_VIPER" not in host:
            raise ValueError(f"{project} trainer host lacks a required integration")
    menu = (unpacked / "VIper/portpilot-viper.exe").read_bytes()
    if not all(word.encode() in menu for word in ("生成载具", "玩家", "曼迪", "传送")):
        raise ValueError("The bundled VIper menu is missing Chinese text")
    if (unpacked / "shvi").exists():
        raise ValueError("Public build must import external ScriptHook")
    shader = temp / "smoke.hlsl"
    result = temp / "smoke.dxil"
    shader.write_text("float4 main() : SV_Target { return float4(1,0,0,1); }", encoding="ascii")
    subprocess.run([str(unpacked / "dxc/dxc.exe"), "-E", "main", "-T", "ps_6_6",
                    "-Fo", str(result), str(shader)], cwd=temp, env=env, check=True)
    if result.read_bytes()[:4] != b"DXBC":
        raise ValueError("Invalid DXIL")
    test = temp / "SaveTests.exe"
    subprocess.run([str(csc), "/nologo", "/codepage:65001", "/out:" + str(test),
                    str(ROOT / "src/SaveLibrary.cs"), str(ROOT / "tests/SaveLibraryTests.cs")], check=True)
    subprocess.run([str(test), str(temp)], check=True, timeout=90)
    log_test = temp / "LaunchLogTests.exe"
    subprocess.run([str(csc), "/nologo", "/platform:x64", "/codepage:65001", "/out:" + str(log_test),
                    "/r:System.IO.Compression.dll",
                    *[str(ROOT / "src" / name) for name in ("Runtime.cs", "Hardware.cs", "AmdRuntime.cs", "AmdPanel.cs", "FoxhoundPanel.cs", "GameLocation.cs", "SaveLibrary.cs", "CrashReport.cs")],
                    "/resource:" + str(temp / "kim-amd-panel.ps1") + ",kim-amd-panel.ps1",
                    "/resource:" + str(temp / "kim-jaxe-panel.ps1") + ",kim-jaxe-panel.ps1",
                    str(temp / "Build.cs"), str(ROOT / "tests/LaunchLogTests.cs")], check=True)
    subprocess.run([str(log_test), str(temp), str(unpacked)], check=True, timeout=90)
    powershell = Path(os.environ["WINDIR"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"
    subprocess.run([sys.executable, str(ROOT / "tests/ReleaseScripts.py"), str(temp), str(unpacked), str(csc)],
                   check=True, timeout=120)
    for name in ("amd", "jaxe"):
        scratch = temp / ("panel-test-" + name)
        scratch.mkdir()
        subprocess.run([str(powershell), "-NoProfile", "-STA", "-ExecutionPolicy", "RemoteSigned", "-File",
                        str(ROOT / "tests/AmdPanelTests.ps1"), str(temp / ("kim-" + name + "-panel.ps1")),
                        str(scratch), str(log_test), str(exe), name], check=True, timeout=60)


def build(component, output, lock):
    if os.name != "nt":
        raise SystemExit("Building the Windows launcher requires Windows x64")
    if sha(component) != lock["sha256"]:
        raise ValueError("Component SHA-256 differs from components.lock.json")
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    output.parent.mkdir(parents=True, exist_ok=True)
    # The legacy save tree can exceed MAX_PATH even when the build path is short.
    parent = str(output.parent)
    extended = "\\\\?\\UNC\\" + parent[2:] if parent.startswith("\\\\") else "\\\\?\\" + parent
    with tempfile.TemporaryDirectory(dir=extended) as name:
        temp = output.parent / Path(name).name
        metadata = temp / "Build.cs"
        entries = [
            "new RuntimeRelease(%s, %s, %s)" % tuple(json.dumps(value) for value in
                (project, release["release"], release["commit"]))
            for project, release in RELEASES.items()
        ]
        # Permit the preview author's measured host and the explicitly identified Kim NVIDIA engines.
        # Each installation must also independently satisfy Project Mandy's per-file and checkpoint checks.
        mandy_hosts = ["865af570a3d3e73aa1a32b2e66c7ed8151e3884909f2db31458d2a4c15790e87"]
        for release in NVIDIA_RELEASES.values():
            mandy_hosts.extend([release["official_exe_sha256"], release["trainer_exe_sha256"]])
        metadata.write_text(
            'internal static class Build { internal const string Id="' + lock["manifest_id"] +
            '"; internal const string AmdPanelHash="' + AMD["files"]["VIctory.ps1"] +
            '"; internal const string JaxePanelHash="' + AMD["files"]["jaxe.ps1"] +
            '"; internal static readonly string[] MandyHosts = {' + ','.join(map(json.dumps, mandy_hosts)) +
            '}; internal static readonly RuntimeRelease[] Releases = {\n    ' +
            ',\n    '.join(entries) + '\n}; }\n', encoding="utf-8")
        with zipfile.ZipFile(component) as archive:
            original = archive.read(AMD_PROJECT + "/VIctory.ps1")
            jaxe_original = archive.read(AMD_PROJECT + "/jaxe.ps1")
        jaxe = temp / "kim-jaxe-panel.ps1"
        jaxe.write_bytes(amd_panel.render(jaxe_original, AMD["files"]["jaxe.ps1"], jaxe=True))
        panel = temp / "kim-amd-panel.ps1"
        panel.write_bytes(amd_panel.render(original, AMD["files"]["VIctory.ps1"]))
        binary = temp / "Kim-GTA6-Launcher.exe"
        src = ROOT / "src"
        subprocess.run([str(csc), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
                        "/codepage:65001", "/utf8output", "/out:" + str(binary),
                        "/win32icon:" + str(ROOT / "assets/kim.ico"),
                        "/win32manifest:" + str(src / "app.manifest"),
                        "/resource:" + str(component) + ",payload.zip",
                        "/resource:" + str(panel) + ",kim-amd-panel.ps1",
                        "/resource:" + str(jaxe) + ",kim-jaxe-panel.ps1",
                        "/r:System.IO.Compression.dll", "/r:System.Windows.Forms.dll", "/r:System.Web.Extensions.dll",
                        "/r:System.Drawing.dll",
                        *map(str, sorted(src.glob("*.cs"))), str(metadata)], check=True)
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
