param([Parameter(Mandatory)][string]$Launcher, [Parameter(Mandatory)][string]$OutputFile)
$ErrorActionPreference = 'Stop'

# Read only the pinned release's default settings and its pure hardware preset function.
$pins = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../amd-upstream.json') -Raw | ConvertFrom-Json
if ((Get-FileHash -LiteralPath $Launcher -Algorithm SHA256).Hash -ne $pins.files.'VIctory.ps1') {
    throw 'The AMD launcher does not match the pinned release.'
}
$tokens = $null
$errors = $null
$tree = [System.Management.Automation.Language.Parser]::ParseFile($Launcher, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw $errors[0] }
$parts = $tree.EndBlock.Statements
foreach ($name in 'Defaults', 'Base') {
    $definition = @($parts | Where-Object {
        $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and
            $_.Left.VariablePath.UserPath -eq $name
    })
    if ($definition.Count -ne 1) { throw "Missing AMD settings block: $name" }
    Set-Variable -Name $name -Value (& ([scriptblock]::Create($definition[0].Right.Extent.Text)))
}
$tier = @($parts | Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -eq 'Get-Tier' })
if ($tier.Count -ne 1) { throw 'Missing AMD Get-Tier' }
. ([scriptblock]::Create($tier[0].Extent.Text))

function Get-Preset([int]$VramGB, [int]$RamGB, [int]$Threads, [string]$Generation) {
    $machine = [pscustomobject]@{ VramGB=$VramGB; RamGB=$RamGB; Threads=$Threads; Gen=$Generation }
    $selected = Get-Tier $machine $Defaults
    if ($selected.Console -ne 'series-s' -or $Defaults.Precompile -ne 'On') { throw 'The pinned AMD startup defaults changed.' }
    $values = @{}
    foreach ($group in @($Base, $selected.Env)) {
        foreach ($key in $group.Keys) {
            if ($key -notmatch '^(VICTORY_|MIMALLOC_)[A-Z0-9_]+$') { throw "Unexpected AMD setting: $key" }
            $values[$key] = [Convert]::ToString($group[$key], [Globalization.CultureInfo]::InvariantCulture)
        }
    }
    return $values
}

$reference = Get-Preset 16 32 16 'RDNA3'
$profiles = [ordered]@{ base=$reference }
function Add-Overrides($Name, $Values) {
    $diff = @{}
    foreach ($key in $Values.Keys) {
        if ($reference[$key] -cne $Values[$key]) { $diff[$key] = $Values[$key] }
    }
    foreach ($key in $reference.Keys) {
        if (-not $Values.ContainsKey($key)) { throw "AMD profile '$Name' unexpectedly removes $key" }
    }
    $profiles[$Name] = $diff
}
Add-Overrides 'vram-low' (Get-Preset 8 32 16 'RDNA3')
Add-Overrides 'vram-medium' (Get-Preset 12 32 16 'RDNA3')
Add-Overrides 'ram-low' (Get-Preset 16 16 16 'RDNA3')
Add-Overrides 'gpu-other' (Get-Preset 16 32 16 'Unknown')
foreach ($threads in 1..24) {
    Add-Overrides "cpu-$threads" (Get-Preset 16 32 $threads 'RDNA3')
}

# Compare the composited profiles against the author's function, including threshold boundaries.
foreach ($video in 8,12,16) { foreach ($ram in 16,24,32) { foreach ($threads in 1,8,11,12,13,16,22,24,32,64) { foreach ($generation in 'RDNA2','RDNA3','RDNA4','Unknown') {
    $actual = $reference.Clone()
    $sections = @("cpu-$([math]::Min($threads,24))")
    if ($video -lt 12) { $sections += 'vram-low' } elseif ($video -lt 16) { $sections += 'vram-medium' }
    if ($ram -lt 24) { $sections += 'ram-low' }
    if ($generation -eq 'Unknown') { $sections += 'gpu-other' }
    foreach ($section in $sections) { foreach ($key in $profiles[$section].Keys) { $actual[$key] = $profiles[$section][$key] } }
    $expected = Get-Preset $video $ram $threads $generation
    if ($actual.Count -ne $expected.Count) { throw 'AMD profile key count differs' }
    foreach ($key in $expected.Keys) {
        if ($expected[$key] -cne $actual[$key]) { throw "AMD preset differs at $video/$ram/$threads/$generation/$key" }
    }
} } } }

$lines = [Collections.Generic.List[string]]::new()
foreach ($section in $profiles.Keys) {
    $lines.Add("[$section]")
    $keys = [string[]]@($profiles[$section].Keys)
    [Array]::Sort($keys, [StringComparer]::Ordinal)
    foreach ($key in $keys) { $lines.Add("$key=$($profiles[$section][$key])") }
}
[IO.File]::WriteAllText($OutputFile, [string]::Join([char]10, $lines) + [char]10, [Text.UTF8Encoding]::new($false))
Write-Output "Verified 360 AMD default profiles against $($pins.release)."
