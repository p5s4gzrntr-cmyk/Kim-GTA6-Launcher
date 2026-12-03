param([string]$PanelFile,[string]$Scratch,[string]$Probe,[string]$Launcher,[string]$Variant="amd")
$ErrorActionPreference = 'Stop'
function Assert($ok,$message) { if (-not $ok) { throw $message } }

# Exercise the shipped panel functions without opening a game or changing any live settings.
$source = [IO.File]::ReadAllText($PanelFile)
$tokens=$null; $errors=$null
[void][Management.Automation.Language.Parser]::ParseFile($PanelFile,[ref]$tokens,[ref]$errors)
Assert (!$errors.Count) 'Panel syntax'
$header = $source.IndexOf('# ---------- window ----------',[StringComparison]::Ordinal)
Assert ($header -gt 0) 'Upstream window boundary'
$defs = Join-Path $Scratch 'amd-panel-functions.ps1'
[IO.File]::WriteAllText($defs,$source.Substring(0,$header),[Text.UTF8Encoding]::new($true))
$engine = Join-Path $Scratch 'AMD local & runtime'
$state = Join-Path $Scratch 'existing profile'
$chosen = Join-Path $Scratch '原游戏 & selected'
$other = Join-Path $Scratch 'default game'
foreach ($dir in @($engine,$state,$chosen,$other,(Join-Path $state 'cache'),(Join-Path $state 'data'))) {
    [void][IO.Directory]::CreateDirectory($dir)
}
$isJaxe=$Variant -like 'jaxe*'
$runner=if($isJaxe){'jaxe.exe'}else{'victory.exe'}
if($isJaxe){
    [IO.File]::WriteAllText((Join-Path $chosen 'MicrosoftGame.Config'),'<Game><Executable Name="game_scarlett_master.exe"/><TitleId>7952987A</TitleId></Game>')
}
$originalGame = Join-Path $chosen 'game_scarlett_master.exe'
[IO.File]::WriteAllBytes($originalGame,[byte[]]@())
[IO.File]::WriteAllBytes((Join-Path $engine $runner),[byte[]]@())
$cache = Join-Path $state 'cache\existing.fixture'
[IO.File]::WriteAllText($cache,'existing cache')
$ini = Join-Path $state 'victory.ini'
[IO.File]::WriteAllLines($ini,@("GameDir=$chosen",'Quality=Medium','Resolution=4K','Console=Series X (heavier)','FrameRate=Uncapped (unstable)','Upscaler=FSR 3','Precompile=Off','Mouse=Off'),[Text.UTF8Encoding]::new($true))
$originalIni = [IO.File]::ReadAllBytes($ini)
$env:KIM_AMD_ENGINE=$engine; $env:KIM_AMD_STATE=$state; $env:KIM_AMD_GAME=$other
$env:KIM_AMD_LAUNCHER=$Probe; $env:KIM_AMD_TRAINER='Off'; $env:KIM_AMD_SCOPE='managed'
$env:KIM_TEST_AMD_RECEIPT=Join-Path $Scratch 'title-request.txt'
$env:KIM_TEST_AMD_DATA=Join-Path $state 'save-sets\existing'
$env:TEMP=$Scratch

# Windows PowerShell must wait for the GUI executable's redirected result channel.
. $defs -NoGui
$env:KIM_AMD_LAUNCHER=$Launcher
$data=Get-KimSaveData $originalGame Off local
Assert ([string]::IsNullOrEmpty($data)) 'WinExe result channel'
$env:KIM_AMD_LAUNCHER=$Probe
function Get-Process { param($Name) return @() }
function Start-Process {
    param($FilePath,$WorkingDirectory,$ArgumentList,[switch]$Wait)
    $script:calls += [pscustomobject]@{Exe=$FilePath; Cwd=$WorkingDirectory; Args=$ArgumentList; Wait=[bool]$Wait;
        Cache=$(if($isJaxe){$env:JAXE_CACHE_DIR}else{$env:VICTORY_CACHE_DIR}); Data=$(if($isJaxe){$env:JAXE_DATA_DIR}else{$env:VICTORY_DATA_DIR}); Mouse=$(if($isJaxe){$env:JAXE_KBM_PC}else{$env:VICTORY_KBM_PC}); Vsync=$(if($isJaxe){$env:JAXE_VSYNC}else{$env:VICTORY_VSYNC})}
}
function Show-Msg($text,$buttons,$icon) {throw "Unexpected dialog: $text"}
$hw=[pscustomobject]@{Gen='RDNA3';VramGB=20;RamGB=32;Threads=16;Cpu='fixture';Gpu='RX 7900 XT'}
$s=Load-Settings
Assert ($s.GameDir -eq $chosen -and $s.Precompile -eq 'Off' -and $s.Console -eq 'Series X (heavier)') 'Existing ini must win'
$script:calls=@();Start-Game $s $hw
Assert ($calls.Count -eq 1 -and $calls[0].Exe -eq (Join-Path $engine $runner)) 'Off must launch only the runner'
Assert ($calls[0].Cwd -eq $engine -and $calls[0].Cache -eq (Join-Path $state 'cache') -and $calls[0].Data -eq $env:KIM_TEST_AMD_DATA) 'Reuse existing engine, cache and save set'
Assert ($calls[0].Mouse -eq '0' -and $calls[0].Vsync -eq '0' -and $calls[0].Args[2] -eq 'series-x') 'Saved gameplay options'
Assert ($calls[0].Args[3] -eq ('"'+$originalGame+'"')) 'Original game argument'
Assert (([IO.File]::ReadAllLines($env:KIM_TEST_AMD_RECEIPT)[0]) -eq $originalGame) 'Use game directory chosen in the panel'

$s.Precompile='On';$env:KIM_AMD_TRAINER='VIper';$env:KIM_AMD_SCOPE='local';$script:calls=@()
Start-Game $s $hw
Assert ($calls.Count -eq 2 -and $calls[0].Wait -and $calls[0].Cwd -eq $engine) 'Only one prep process when enabled'
$cmd=[IO.File]::ReadAllText($calls[0].Exe)
Assert ($cmd.Contains("$runner shaders") -and $cmd.Contains("$runner warm") -and $cmd.Contains('game_scarlett_master.exe')) 'Upstream shader preparation'
Assert ($calls[1].Args[3] -eq ('"'+[IO.Path]::ChangeExtension($originalGame,'.kim-viper019-cn.viper')+'"') -and $calls[1].Data -eq (Join-Path $state 'data')) 'VIper, original local data'
Assert ([Convert]::ToBase64String($originalIni) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes($ini))) 'Launching must not rewrite existing preferences'
Assert ([IO.File]::ReadAllText($cache) -eq 'existing cache') 'Existing cache was touched'
# Construct the actual WinForms controls up to the display call, without a desktop window.
$begin=$source.IndexOf('$Red = [Drawing.Color]',[StringComparison]::Ordinal)
$end=$source.IndexOf('# Tall enough for every row',[StringComparison]::Ordinal)
Assert ($begin -gt $header -and $end -gt $begin) 'Upstream WinForms layout'
$layout=Join-Path $Scratch 'amd-layout.ps1'
[IO.File]::WriteAllText($layout,$source.Substring($begin,$end-$begin),[Text.UTF8Encoding]::new($true))
$s=Load-Settings
. $layout
try {
    foreach($key in @('Quality','Resolution','Console','FrameRate','Upscaler','UpscaleQuality','FrameGen','Mouse','Precompile')){
        Assert ($boxes[$key] -is [Windows.Forms.ComboBox]) ('Missing upstream control: '+$key)
    }
    if($Variant -eq 'jaxe'){
        Assert ($boxes['AntiLag'] -is [Windows.Forms.ComboBox] -and $boxes['WorldDetail'] -is [Windows.Forms.ComboBox]) 'New AMD quality and Anti-Lag 2 controls'
    }
    Assert ($boxes['Precompile'].SelectedItem -eq 'Off' -and $boxes['Mouse'].SelectedItem -eq 'Off') 'Saved dropdown values'
    $boxes['Console'].SelectedItem='Series S';$boxes['Resolution'].SelectedItem='1080p'
    $boxes['FrameGen'].SelectedItem='FSR 3 FG';$boxes['Precompile'].SelectedItem='On'
    Read-Form; Save-Settings $s
    $saved=Load-Settings
    Assert ($saved.FrameGen -eq 'FSR 3 FG' -and $saved.Console -eq 'Series S' -and $saved.Precompile -eq 'On') 'Native controls must edit and persist'
} finally {$f.Dispose()}
Write-Output 'OK actual native WinForms settings controls and save/reload'
Write-Output 'OK native AMD settings, existing local deployment, Off/On warmup, managed saves and VIper selection'
