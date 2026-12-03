"""Qualify only the selected Kim renderer that signalled this isolated launch."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time

import pm_runtime


def identity(pid):
    try:
        return pm_runtime.identity(pid)
    except (OSError, ValueError, RuntimeError):
        return None


def run(session, parent_pid, parent_created):
    run_dir = session.parent
    home = run_dir / "shvi"
    settings = json.loads(session.read_text(encoding="utf-8-sig"))
    expected = Path(settings["renderer"]).resolve()
    processed = set()
    active = None
    last_seen = time.monotonic()
    while True:
        for marker in home.glob("kim-mandy-*-*.ready"):
            if marker.name in processed:
                continue
            match = re.fullmatch(r"kim-mandy-(\d+)-(\d+)\.ready", marker.name)
            if not match:
                continue
            pid, created = map(int, match.groups())
            actual = identity(pid)
            if not actual or int(actual["created"]) != created or Path(actual["image"]).resolve() != expected:
                processed.add(marker.name)
                continue
            processed.add(marker.name)
            active = (pid, created)
            state = {"pid": pid, "identity": actual, "binary": str(expected), "run": str(run_dir),
                     "data_dir": settings["data"], "native_environment": {"SHVI_HOME": str(home)}}
            state_file = run_dir / "state.json"
            pm_runtime.write_json(state_file, state)
            with (run_dir / "qualification.log").open("a", encoding="utf-8") as log:
                log.write("Qualifying " + settings["project"] + " PID " + str(pid) + "\n")
                log.flush()
                tool = Path(__file__).with_name("qualify_trainer.py")
                subprocess.run([sys.executable, "-I", "-B", str(tool), "--state", str(state_file),
                                "--exe", settings["game"], "--wait-seconds", "600"],
                               stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT, check=False)
            last_seen = time.monotonic()
        owner = identity(parent_pid)
        current = identity(active[0]) if active else None
        if ((owner and int(owner["created"]) == parent_created) or
                (current and int(current["created"]) == active[1])):
            last_seen = time.monotonic()
        elif time.monotonic() - last_seen > 25:
            return
        time.sleep(1.5)


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(), int(sys.argv[2]), int(sys.argv[3]))
