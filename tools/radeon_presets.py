"""Read the preset data from the two pinned Radeon distributions."""
import json
import re
from pathlib import Path


def defaults(project, runtime):
    if project == "DexNom-RayTime":
        preset = json.loads((runtime / "RUNTIME-PRESET.json").read_text(encoding="utf-8-sig"))
        if preset["extra_arguments"] != ["--console", "series-x"] or preset["environment"] != {"VICTORY_RAY_TRACING": "0"}:
            raise ValueError("Unrecognized DexNom RayTime preset")
        return b"[base]\nVICTORY_RAY_TRACING=0\n"

    script = (runtime / "RAZDA4A XEN.bat").read_text(encoding="utf-8-sig")
    first = script.index('set "VICTORY_LOG=')
    last = script.index('set "FG_LABEL=', first)
    groups = {"base": {}, "safe": {}}
    section = "base"
    for line in script[first:last].splitlines():
        line = line.strip()
        if line == 'if "%XEN_FRAMEGEN%"=="1" (':
            section = "framegen"
        elif line == 'if /I "%XEN_PROFILE%"=="safe" (':
            section = "safe"
        elif line == ")":
            section = "base"
        elif line.startswith('set "VICTORY_'):
            match = re.fullmatch(r'set "(VICTORY_[A-Z0-9_]+)=([^"]*)"', line)
            if not match:
                raise ValueError("Unexpected XEN preset assignment: " + line)
            key, value = match.groups()
            if key == "VICTORY_LOG_FILE" or section == "framegen":
                continue
            if key == "VICTORY_FIDELITYFX_FRAMEGEN" and value == "%XEN_FRAMEGEN%":
                value = "0"
            if "%" in value or key in groups[section]:
                raise ValueError("Unresolved or duplicate XEN preset: " + key)
            groups[section][key] = value
        elif line and not line.startswith("REM") and line != 'if "%XEN_SKIP_INTRO%"=="1" set "VICTORY_SKIP_INTRO=1"':
            raise ValueError("Unrecognized XEN preset line: " + line)
    if groups["base"].get("VICTORY_FIDELITYFX_FRAMEGEN") != "0" or groups["safe"].get("VICTORY_SEGMENT_TIGHT") != "85":
        raise ValueError("Missing XEN native or low-VRAM preset")
    return "".join("[" + name + "]\n" + "".join(k+"="+v+"\n" for k,v in values.items())
                   for name, values in groups.items()).encode("ascii")


def verify(folder, catalogue, sha, create=False):
    for project, release in catalogue.items():
        runtime = folder / project
        preset_path = runtime / "kim-defaults.ini"
        names = {p.relative_to(runtime).as_posix() for p in runtime.rglob("*") if p.is_file() and p != preset_path}
        if names != set(release["files"]):
            raise ValueError(f"{project} payload differs: {names ^ set(release['files'])}")
        for name, digest in release["files"].items():
            if sha(runtime / name) != digest:
                raise ValueError(f"{project} hash mismatch: {name}")
        if sha(folder / "sources" / (project + "-upstream.zip")) != release["source_sha256"]:
            raise ValueError(f"{project} corresponding source differs")
        expected = defaults(project, runtime)
        if create and not preset_path.exists():
            preset_path.write_bytes(expected)
        if preset_path.read_bytes() != expected:
            raise ValueError(f"{project} Kim preset differs from the pinned launcher")
