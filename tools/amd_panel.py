"""Create the Kim entry point from the pinned VIctory-AMD settings panel at build time."""
import hashlib
from pathlib import Path


def render(original, expected, jaxe=False):
    if hashlib.sha256(original).hexdigest() != expected:
        raise ValueError("VIctory-AMD settings panel differs from its pinned source")
    ps = original.decode("utf-8-sig").replace("\r\n", "\n")

    def replace(old, new):
        nonlocal ps
        if ps.count(old) != 1:
            raise ValueError("VIctory-AMD integration point changed: " + old)
        ps = ps.replace(old, new)

    # Keep upstream's controls and Get-Tier. Private, per-launch paths separate the
    # read-only engine from the writable user profile on a bundled installation.
    replace("$Root = $PSScriptRoot", "$Root = $env:KIM_AMD_STATE\n$Engine = $env:KIM_AMD_ENGINE")
    runner = "jaxe.exe" if jaxe else "victory.exe"
    replace(f"Join-Path $Root '{runner}'", f"Join-Path $Engine '{runner}'")
    ps = ps.replace('$Root\\version.txt', '$Engine\\version.txt')
    replace('"$Root\\fidelityfx"', '"$Engine\\fidelityfx"')
    ps = ps.replace('-WorkingDirectory $Root', '-WorkingDirectory $Engine')
    replace("    if (-not $s.GameDir) {", """    if (-not $s.GameDir -and $env:KIM_AMD_GAME) { $s.GameDir = $env:KIM_AMD_GAME }
    if (-not $s.GameDir) {""")
    # The selector is invoked on Play, after the user can change the game folder.
    # Output is ASCII framed so paths also survive Windows PowerShell 5.1's code page.
    helper = (Path(__file__).resolve().parents[1] / "src/AmdTitle.ps1").read_text(encoding="utf-8-sig")
    replace("function Start-Game($s, $hw) {", helper + "\nfunction Start-Game($s, $hw) {")
    replace("    if (-not $NoGui) { Copy-OldSaves }", """    if ($env:KIM_AMD_SCOPE -eq 'local' -and -not $NoGui) { Copy-OldSaves }""")
    replace("    Set-GameEnv $s $tier\n", """    $game = Join-Path $s.GameDir $GameExeName
    $scope = $env:KIM_AMD_SCOPE
    if ($tier.Env.Contains('VICTORY_DATA_DIR')) { $scope = 'local' }
    try { $savedData = Get-KimSaveData $game $env:KIM_AMD_TRAINER $scope }
    catch { Show-Msg $_.Exception.Message 'OK' 'Error' | Out-Null; return }
    if ($env:KIM_AMD_TRAINER -eq 'VIper') { $game = [IO.Path]::ChangeExtension($game, '.kim-viper019-cn.viper') }
    Set-GameEnv $s $tier
    if ($savedData) { $env:VICTORY_DATA_DIR = $savedData }
""")
    # New-PrepCmd continues to translate from the original game and its shaders.rpf.
    replace('"`"$(Join-Path $s.GameDir $GameExeName)`""', '"`"$game`""')
    if jaxe:
        ps = ps.replace("VICTORY_DATA_DIR", "JAXE_DATA_DIR")
    return b"\xef\xbb\xbf" + ps.replace("\n", "\r\n").encode("utf-8")
