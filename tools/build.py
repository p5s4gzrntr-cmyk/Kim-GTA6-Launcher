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
import xml.etree.ElementTree as ET

import amd_panel
ROOT = Path(__file__).resolve().parents[1]
LOCK = ROOT / "components.lock.json"
MANDY_SOURCE = "ProjectMandy-v0.1.0-preview.1-portable-source.zip"
MANDY_SHA256 = "b2fc8966e8c91b6fd486381219c9e854ca7aacaedf7a562bc0d29acaf5b49342"
AMD_PROJECT = "VIctory-AMD"
AMD = json.loads((ROOT / "amd-upstream.json").read_text(encoding="utf-8"))
FOXHOUND = json.loads((ROOT / "foxhound-upstream.json").read_text(encoding="utf-8"))
DARNER = json.loads((ROOT / "darner-upstream.json").read_text(encoding="utf-8"))
RELEASES = {"Darner": DARNER, "Foxhound": FOXHOUND, AMD_PROJECT: AMD}
PROJECTS = tuple(RELEASES)
SHARED_COMPONENTS = {"crt", "dxc", "licenses", "VIper", "sources", "Mandy", "offline"}
MOD_SOURCES = {"VIper-0.2.19.zip", "VIper-PortPilot.zip"}


def sha(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def verify_offline_components(folder):
    pinned = json.loads((ROOT / "offline-components.json").read_text(encoding="utf-8"))["files"]
    files = {p.relative_to(folder).as_posix(): sha(p)
             for section in ("Mandy", "offline") for p in (folder / section).rglob("*") if p.is_file()}
    if files != pinned:
        bad = sorted(name for name in set(pinned) | set(files) if pinned.get(name) != files.get(name))
        raise ValueError(f"Unexpected, missing or modified offline component: {bad}")


def verify_amd(folder):
    runtime = folder / AMD_PROJECT
    hashes = AMD["files"]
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
    expected = dict(FOXHOUND["files"])
    if "D3D12/D3D12Core.dll" in files:
        expected["D3D12/D3D12Core.dll"] = "8a23d826b25b4329522ff451cb52b7f2b34d7f2913cfeb878371ce8bd765fe2d"
        for name in ("amd_fidelityfx_loader_dx12.dll", "amd_fidelityfx_framegeneration_dx12.dll", "AMD-FidelityFX-SDK-LICENSE.md"):
            expected["fidelityfx/" + name] = AMD["files"]["fidelityfx/" + name]
    if files != expected:
        raise ValueError("Foxhound files differ from the official release or verified app-local runtime")
    if sha(folder / "sources/Foxhound-upstream.zip") != FOXHOUND["source_sha256"]:
        raise ValueError("Foxhound source differs from its pinned commit")


def verify_darner_and_viper(folder):
    required = {
        "Darner/darner.exe": DARNER["runner_sha256"],
        "Mandy/darner.exe": DARNER["mandy_runner_sha256"],
        "sources/Darner-upstream.zip": DARNER["source_sha256"],
        "VIper/viper.exe": "d622e1b8c6aea3ef936651dae4d09e1633afec235d78cab7d8efdd08881fd5d7",
        "sources/VIper-0.2.19.zip": "85aac0cc4384adb06e33c80038133e482c2846c6b2cbdea54daa8628875ef5f9",
        "VIper/viper_trainer.dll": "8112109c737aef993019fa09495f6d42172b6e4e59ed8575503ac1799adcdb64",
    }
    for name, digest in required.items():
        if sha(folder / name) != digest:
            raise ValueError("Wrong component: " + name)
    if (folder / "shvi/plugins/trainer.asi").exists() or (folder / "VIper/portpilot-viper.exe").exists():
        raise ValueError("Obsolete trainer payload")
    with zipfile.ZipFile(folder / "sources/VIper-PortPilot.zip") as source:
        movie = source.read("crates/viper/menu/menu.gfx")
        if movie not in (folder / "VIper/viper_trainer.dll").read_bytes():
            raise ValueError("The translated VIper movie is missing")


def pack(folder, output):
    if output == folder or folder in output.parents:
        raise ValueError("Choose an output outside the component directory")
    if sha(folder / "sources" / MANDY_SOURCE) != MANDY_SHA256:
        raise ValueError("Project Mandy preview source differs from its pin")
    files = sorted((path.relative_to(folder).as_posix(), path)
                   for path in folder.rglob("*") if path.is_file())
    names = {name for name, _ in files}
    extra_roots = {name.split("/", 1)[0] for name in names} - SHARED_COMPONENTS - set(PROJECTS) - {"files.sha256"}
    if extra_roots:
        raise ValueError(f"Unexpected project payload: {sorted(extra_roots)}")
    verify_offline_components(folder)
    verify_darner_and_viper(folder)
    verify_amd(folder)
    verify_foxhound(folder)
    if any("buns" in name.lower() for name in names):
        raise ValueError("The retired Buns package must not be distributed")
    required_sources = MOD_SOURCES | {MANDY_SOURCE} | {project + "-upstream.zip" for project in PROJECTS}
    sources = {name[8:] for name in names if name.startswith("sources/") and name.endswith(".zip")}
    if sources != required_sources:
        raise ValueError(f"Unexpected or missing corresponding source: {sorted(sources ^ required_sources)}")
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
    modes = {project: ["Off","VIper"] for project in PROJECTS}
    for project in ["Darner", "Foxhound"]:
        modes[project].append("ProjectMandy")
    expected = {f"{project} mod={mode}" for project, supported in modes.items() for mode in supported}
    actual = {" ".join(line.split()[:2]) for line in plans}
    if actual != expected or len(plans) != len(expected):
        raise ValueError(f"Launch plans disagree with the catalogue: {actual ^ expected}")
    unpacked = home / "versions" / lock["manifest_id"]
    env = os.environ.copy()
    env["PATH"] = os.pathsep.join(map(str, [unpacked / "crt", unpacked / "dxc",
                                           Path(os.environ["WINDIR"]) / "System32"]))
    # The extractor also installs app-local D3D12 and FSR copies required by the original panels.
    for project in ("Foxhound", "Darner", "Mandy"):
        if sha(unpacked / project / "D3D12/D3D12Core.dll") != sha(unpacked / "offline/Agility-1.614.1/D3D12Core.dll"):
            raise ValueError("Incorrect app-local Agility runtime for " + project)
    for project in ("Foxhound", "Mandy"):
        for dll in ("amd_fidelityfx_loader_dx12.dll", "amd_fidelityfx_framegeneration_dx12.dll"):
            if sha(unpacked / project / "fidelityfx" / dll) != sha(unpacked / AMD_PROJECT / "fidelityfx" / dll):
                raise ValueError("Incorrect app-local FidelityFX runtime for " + project)
    engines = {"Darner": "darner.exe", AMD_PROJECT: "jaxe.exe", "Foxhound": "victory.exe"}
    for project in PROJECTS:
        engine = unpacked / project / engines[project]
        run = subprocess.run([str(engine), "--help"], env=env, cwd=engine.parent,
                             capture_output=True, check=True, timeout=45)
        if len(run.stdout + run.stderr) < 50:
            raise ValueError(project + " returned no help")
        if project == "Foxhound":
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
    amd_runner = unpacked / AMD_PROJECT / "jaxe.exe"
    for command, option in [("run", "--execute"), ("shaders", "--jobs"), ("warm", "--jobs")]:
        cli = subprocess.run([str(amd_runner), command, "--help"], env=env, cwd=amd_runner.parent,
                             capture_output=True, check=True, timeout=45)
        if option.encode() not in cli.stdout + cli.stderr:
            raise ValueError(f"Unexpected AMD CLI for {command}")
    verify_darner_and_viper(unpacked)
    engine = unpacked / "Darner/darner.exe"
    about = subprocess.run([str(engine), "play", "--help"], cwd=engine.parent, env=env,
                           capture_output=True, check=True, timeout=40)
    if b"--framegen" not in about.stdout + about.stderr:
        raise ValueError("Darner missing its native graphics options")
    if (unpacked / "shvi").exists() or (unpacked / "Mandy/shvi_core.dll").exists():
        raise ValueError("The public package must use an external ScriptHook installation")
    for name in ("darner.exe", "victory.exe"):
        content = (unpacked / "Mandy" / name).read_bytes()
        if b"shvi_core.dll" not in content.lower() or b"victory_on_title_mapped" not in content:
            raise ValueError("Missing Mandy callback in " + name)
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
                    "/r:System.IO.Compression.dll", "/r:System.Web.Extensions.dll",
                    *[str(ROOT / "src" / name) for name in ("Runtime.cs", "ViperCopy.cs", "MandyAddon.cs", "MandyBindings.cs", "OfflineRuntimes.cs", "Hardware.cs", "AmdRuntime.cs", "AmdPanel.cs", "FoxhoundPanel.cs", "GameLocation.cs", "SaveLibrary.cs", "CrashReport.cs")],
                    "/resource:" + str(temp / "kim-amd-panel.ps1") + ",kim-amd-panel.ps1",
                    "/resource:" + str(temp / "kim-jaxe-panel.ps1") + ",kim-jaxe-panel.ps1",
                    "/resource:" + str(temp / "kim-jaxe-legacy-panel.ps1") + ",kim-jaxe-legacy-panel.ps1",
                    str(temp / "Build.cs"), str(ROOT / "tests/LaunchLogTests.cs")], check=True)
    subprocess.run([str(log_test), str(temp), str(unpacked)], check=True, timeout=90)
    powershell = Path(os.environ["WINDIR"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"
    for name in ("amd", "jaxe", "jaxe-legacy"):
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
    manifest = ROOT / "src/app.manifest"
    identity = ET.parse(manifest).find("{urn:schemas-microsoft-com:asm.v1}assemblyIdentity")
    version = identity.get("version", "") if identity is not None else ""
    if len(version.split(".")) != 4 or not all(part.isascii() and part.isdigit() for part in version.split(".")):
        raise ValueError("src/app.manifest needs a four-part assemblyIdentity version, such as 1.5.0.0")
    tag = "v" + (version[:-2] if version.endswith(".0") else version)
    if output is None or output.is_dir():
        destination = Path.cwd() / "dist" if output is None else output
        output = destination / ("Kim-GTA6-Launcher-" + tag + ".exe")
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
        # The separate, user-configured Mandy preview also accepts verified older local installations.
        legacy_hosts = json.loads((ROOT / "nvidia-upstream.json").read_text(encoding="utf-8"))
        mandy_hosts = ["865af570a3d3e73aa1a32b2e66c7ed8151e3884909f2db31458d2a4c15790e87"]
        for release in [legacy_hosts, *legacy_hosts.get("additional_releases", {}).values()]:
            mandy_hosts.extend([release["official_exe_sha256"], release["trainer_exe_sha256"]])
        metadata.write_text(
            '[assembly:System.Reflection.AssemblyVersion(' + json.dumps(version) + ')]\n' +
            'internal static class Build { internal const string VersionTag=' + json.dumps(tag) +
            '; internal const string Id="' + lock["manifest_id"] +
            '"; internal const string AmdPanelHash="' + AMD["files"]["VIctory.ps1"] +
            '"; internal const string JaxePanelHash="' + AMD["files"]["jaxe.ps1"] +
            '"; internal const string LegacyJaxePanelHash="' + AMD["files"]["jaxe-12.01.1.ps1"] +
            '"; internal static readonly string[] MandyHosts = {' + ','.join(map(json.dumps, mandy_hosts)) +
            '}; internal static readonly RuntimeRelease[] Releases = {\n    ' +
            ',\n    '.join(entries) + '\n}; }\n', encoding="utf-8")
        with zipfile.ZipFile(component) as archive:
            original = archive.read(AMD_PROJECT + "/VIctory.ps1")
            jaxe_original = archive.read(AMD_PROJECT + "/jaxe.ps1")
            legacy_jaxe = archive.read(AMD_PROJECT + "/jaxe-12.01.1.ps1")
        legacy = temp / "kim-jaxe-legacy-panel.ps1"
        legacy.write_bytes(amd_panel.render(legacy_jaxe, AMD["files"]["jaxe-12.01.1.ps1"], jaxe=True))
        jaxe = temp / "kim-jaxe-panel.ps1"
        jaxe.write_bytes(amd_panel.render(jaxe_original, AMD["files"]["jaxe.ps1"], jaxe=True))
        panel = temp / "kim-amd-panel.ps1"
        panel.write_bytes(amd_panel.render(original, AMD["files"]["VIctory.ps1"]))
        binary = temp / "Kim-GTA6-Launcher.exe"
        src = ROOT / "src"
        subprocess.run([str(csc), "/nologo", "/target:winexe", "/platform:x64", "/optimize+",
                        "/codepage:65001", "/utf8output", "/out:" + str(binary),
                        "/win32icon:" + str(ROOT / "assets/kim.ico"),
                        "/win32manifest:" + str(manifest),
                        "/resource:" + str(component) + ",payload.zip",
                        "/resource:" + str(panel) + ",kim-amd-panel.ps1",
                        "/resource:" + str(jaxe) + ",kim-jaxe-panel.ps1",
                        "/resource:" + str(legacy) + ",kim-jaxe-legacy-panel.ps1",
                        "/r:System.IO.Compression.dll", "/r:System.Windows.Forms.dll", "/r:System.Web.Extensions.dll",
                        "/r:System.Drawing.dll", "/r:System.Net.Http.dll", "/r:System.Runtime.Serialization.dll",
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
        if action == "build":
            command.add_argument(last, type=Path, nargs="?", help="Optional EXE path or existing directory. Defaults to a versioned EXE in dist/")
        else:
            command.add_argument(last, type=Path)
    args = parser.parse_args()
    if args.command == "pack":
        pack(args.component_directory.resolve(), args.output_zip.resolve())
    else:
        lock = json.loads(LOCK.read_text(encoding="utf-8"))
        if args.command == "extract":
            extract(args.release_exe.resolve(), args.component_zip.resolve(), lock)
        else:
            output = args.output_exe.resolve() if args.output_exe is not None else None
            build(args.component_zip.resolve(), output, lock)


if __name__ == "__main__":
    main()
