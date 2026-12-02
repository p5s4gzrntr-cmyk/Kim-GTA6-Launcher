"""Run the original native menu flow against a small argument-recording engine."""
import base64
import os
from pathlib import Path
import shutil
import subprocess
import sys

scratch, components, compiler = map(Path, sys.argv[1:])
base = scratch / "release-script-check"
base.mkdir()
source = base / "Stub.cs"
source.write_text("""\
using System;
using System.IO;
using System.Text;
internal static class Stub {
    public static int Main(string[] args) {
        string command=String.Join("|",Array.ConvertAll(args,a=>Convert.ToBase64String(Encoding.UTF8.GetBytes(a))));
        File.AppendAllText(Environment.GetEnvironmentVariable("KIM_TEST_ARGS"),command+Environment.NewLine);
        return 0;
    }
}
""", encoding="ascii")
runner = base / "probe.exe"
subprocess.run([str(compiler), "/nologo", "/out:" + str(runner), str(source)], check=True)
game = base / "游戏 & 100% ! 目录" / "game_scarlett_master.exe"
game.parent.mkdir()
game.touch()
copy = game.with_suffix(".kim-zh.viper")
copy.touch()
shell = Path(os.environ["WINDIR"]) / "System32/cmd.exe"
for project in ("VIctory-Hydra", "Broadside-RT"):
    engine = base / project
    engine.mkdir()
    stock = components / project
    shutil.copyfile(runner, engine / "victory.exe")
    core = engine / "D3D12/D3D12Core.dll"
    core.parent.mkdir()
    shutil.copyfile(stock / "D3D12/D3D12Core.dll", core)
    for script in stock.glob("kim-play*.cmd"):
        shutil.copyfile(script, engine / script.name)
    state = base / ("state-" + project)
    state.mkdir()
    receipt = state / "args.txt"
    env = dict(os.environ, VICTORY_GAME_DIR=str(game.parent), VICTORY_HOME=str(state),
               VICTORY_RUNNER=str(engine / "victory.exe"), VICTORY_AUTOTUNE="0",
               KIM_TEST_ARGS=str(receipt))
    cases = ([("kim-play.cmd", [], "run"), ("kim-play-4gb.cmd", [], "run")]
             if project == "VIctory-Hydra" else
             [("kim-play.cmd", [], "play"), ("kim-play.cmd", ["last"], "play"),
              ("kim-play.cmd", ["precompile", "all"], "precompile")])
    for script, switches, action in cases:
        for title in (game, copy):
            receipt.write_text("", encoding="ascii")
            env["KIM_GAME_TITLE"] = str(title)
            run = subprocess.run([str(shell), "/d", "/v:off", "/c", ".\\" + script, *switches],
                                 cwd=engine, env=env, input=b"\r\n", capture_output=True, timeout=40)
            if run.returncode:
                raise RuntimeError(f"{project} {script} failed: {run.stdout[-500:]!r} {run.stderr[-500:]!r}")
            calls = [[base64.b64decode(arg).decode("utf-8") for arg in line.split("|")]
                     for line in receipt.read_text().splitlines()]
            if not calls or calls[-1][:2] != [action, str(title)]:
                raise ValueError(f"Wrong {project} {action} argument: {calls!r}")
            if action == "run" and "--execute" not in calls[-1]:
                raise ValueError("Hydra did not start the selected title")
            if action == "precompile" and "--every-pipeline" not in calls[-1]:
                raise ValueError("Broadside lost its explicit precompile choice")
print("OK Hydra 4GB/default and Broadside menu, last/precompile with original and VIper titles")
