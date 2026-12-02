"""Keep the release scripts intact and derive Kim entries that take an external game path."""


def scripts(project, folder):
    if project == "VIctory-Hydra":
        inputs = {"kim-play.cmd": "Play-VIctory.cmd", "kim-play-4gb.cmd": "Play-VIctory-4GB.cmd"}
    else:
        inputs = {"kim-play.cmd": "PLAY.cmd"}
    result = {}
    for output, name in inputs.items():
        script = (folder / name).read_text(encoding="utf-8-sig")
        if project == "VIctory-Hydra":
            old = r'run "%VICTORY_GAME_DIR%\game_scarlett_master.exe" --console'
            if script.count(old) != 1:
                raise ValueError("Hydra launch command changed")
            script = script.replace(old, 'run "%KIM_GAME_TITLE%" --console')
        else:
            # Run from the verified engine directory. Read the title via delayed expansion
            # (no CALL/re-expansion), including names with spaces, percent, & or !.
            changes = {
                'set "VX=%~dp0victory.exe"': 'set "VX=.\\victory.exe"',
                'if not exist "%~dp0game_scarlett_master.exe"': 'if not exist "!KIM_GAME_TITLE!"',
                '  echo Put PLAY.cmd and victory.exe into the folder of your own dump of the game.':
                    '  echo Pick the original game file in Kim and try again.',
                'set "HERE=%~dp0"': 'set "HERE=.\\"',
                'set "HOME_V=%VICTORY_HOME%"': 'set "HOME_V=!VICTORY_HOME!"',
                'set "LAST=%HOME_V%\\launcher-last.cmd"': 'set "LAST=!HOME_V!\\launcher-last.cmd"',
                'set "SETS=%HOME_V%\\victory-settings.txt"': 'set "SETS=!HOME_V!\\victory-settings.txt"',
                'if exist "%LAST%" call "%LAST%"':
                    'if exist "!LAST!" (\n  pushd "!HOME_V!"\n  call .\\launcher-last.cmd\n  popd\n)',
                '"%VX%" play !ARGS!': '"!VX!" play "!KIM_GAME_TITLE!" !ARGS!',
                '"%VX%" precompile !ARGS!': '"!VX!" precompile "!KIM_GAME_TITLE!" !ARGS!',
            }
            for old, new in changes.items():
                if script.count(old) != (3 if " precompile !ARGS!" in old else 1):
                    raise ValueError("Broadside integration point changed: " + old)
                script = script.replace(old, new)
            # The release's two executables are byte-identical. Keep one copy and use
            # the bundled Agility core on Windows 10; no download is needed.
            start = script.index("\n:win10\n")
            end = script.index("\n:fromf1\n", start)
            script = script[:start] + '\n:win10\ngoto :eof\n' + script[end:]
            script = script.replace('"%~dp0crash-*.log"', '".\\crash-*.log"')
            for variable in ["HOME_V", "SETS", "LAST"]:
                script = script.replace("%" + variable + "%", "!" + variable + "!")
        result[output] = script.replace("\n", "\r\n").encode("utf-8")
    return result


def verify(folder, catalogue, digest, create=False):
    for project, release in catalogue.items():
        runtime = folder / project
        sources = folder / "sources" / (project + "-upstream.zip")
        if digest(sources) != release["source_sha256"]:
            raise ValueError(project + " upstream source checksum mismatch")
        for path, checksum in release["files"].items():
            if digest(runtime / path) != checksum:
                raise ValueError(project + " checksum mismatch: " + path)
        adapters = scripts(project, runtime)
        for name, expected in adapters.items():
            path = runtime / name
            if create:
                path.write_bytes(expected)
            if path.read_bytes() != expected:
                raise ValueError(project + " launch script mismatch")
        actual = {p.relative_to(runtime).as_posix() for p in runtime.rglob("*") if p.is_file()}
        if actual != set(release["files"]) | set(adapters):
            raise ValueError(project + " unexpected runtime files")
