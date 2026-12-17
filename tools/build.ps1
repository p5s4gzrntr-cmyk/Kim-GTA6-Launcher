param(
    [Parameter(Mandatory=$true)][string]$MenyooPackage,
    [Parameter(Mandatory=$true)][string]$NewPackages,
    [Parameter(Mandatory=$true)][string]$Output,
    [Parameter(Mandatory=$true)][string]$KerosenePackage,
    [Parameter(Mandatory=$true)][string]$VodkaPackage,
    [Parameter(Mandatory=$true)][string]$VodkaChineseExecutable,
    [Parameter(Mandatory=$true)][string]$VodkaRuntimes,
    [Parameter(Mandatory=$true)][string]$NeuralModel
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if((Get-FileHash -LiteralPath $MenyooPackage).Hash -ne 'B10C54A61245D25622AAB6DDCA90E62F3E88004E08F414527B92A77DFB0A797E'){ throw 'Unexpected Menyoo archive' }
function New-MenuResources([string]$file,[string]$zipPath) {
    $source=[IO.Compression.ZipFile]::OpenRead($file)
    $prefix='Menyoo-DX12-v4.3.1-Windows-x64/'
    try {
        $outZip=[IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach($e in $source.Entries) {
                if(!$e.Name -or !$e.FullName.StartsWith($prefix,[StringComparison]::Ordinal)){continue}
                $name=$e.FullName.Substring($prefix.Length)
                if($name -eq 'bins/both/MenyooDX12.dll'){$name='mods/MenyooDX12.dll'}
                elseif($name -eq 'LICENSE'){$name='Menyoo-LICENSE.txt'}
                elseif($name -match '^menyooStuff/[^:]+[.](json|txt|ini|png)$'){$name="mods/$name"}
                else {continue}
                if($name -match '(^|/)\.\.(/|$)|\\|:'){throw 'Invalid entry'}
                $entry=$outZip.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
                $stream=$e.Open()
                try {$to=$entry.Open();try {$stream.CopyTo($to)} finally {$to.Dispose()}} finally {$stream.Dispose()}
            }
        } finally {$outZip.Dispose()}
    } finally {$source.Dispose()}
}
$resources = [ordered]@{
    'bogdy.zip' = @('bogdy.zip','1e9e7215a0d37959cd84415e6ef56d261ca849b9901ab50b2125608f24627c70')
    'rdna.zip' = @('vodka-rdna-win64.zip','7a26a97c64766519752344255ce749b6644f89898186bc57dce21d4b1787683f')
}
$embedded = foreach ($resource in $resources.GetEnumerator()) {
    $base = $NewPackages
    $file = Join-Path $base $resource.Value[0]
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $resource.Value[1]) {
        throw "SHA-256 mismatch for $file"
    }
    "/resource:$file,$($resource.Key)"
}
if ((Get-FileHash -LiteralPath $KerosenePackage -Algorithm SHA256).Hash -ne '33a200f8edf30075c761b999ea4f0fbc10a15a06d10a95efa26d8c95dc9ac4a5') {
    throw 'Kerosene official Larp/Vodka ZIP SHA-256 mismatch'
}
if ((Get-FileHash -LiteralPath $VodkaPackage -Algorithm SHA256).Hash -ne '33adef9bf127396137a40876e6ff0eae59da65ca95745c61224234db10961971') {
    throw 'Vodka official ZIP SHA-256 mismatch'
}
$localizedVodka = [IO.File]::ReadAllBytes($VodkaChineseExecutable)
if (![Text.Encoding]::ASCII.GetString($localizedVodka).Contains('VODKA-BUILD-ID:v0.7.7-kim-f10-zh;')) {
    throw 'Vodka executable does not have the expected v0.7.7 F10 localization build ID'
}
$localizedVodka = $null

function New-VodkaRuntimeBundle([string]$Source,[string]$Destination) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    # The official Vodka download script pins these exact runtime files and licenses.
    $files = [ordered]@{
        'D3D12/D3D12Core.dll' = '70a6d47d335b4a15180544c01a35b84474522a369dc582d85fe057313a3aeaa0'
        'D3D12/LICENSE.txt' = 'c30b054818f141f016901bbb6260069bed3bdb0ee30bbad52f389258ec1a50af'
        'D3D12/LICENSE-CODE.txt' = '903df5512f7d02609fed0c780a9b704f5a3eeb6e4d84ebe42a29845c81899a3c'
        'dlss/nvngx_dlss.dll' = 'd00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e'
        'dlss/LICENSE.txt' = 'd4216e39ebef5f9b50a6712ebb37beeb5379862a67733a9999c651f21592aaf0'
        'streamline/sl.interposer.dll' = 'b1d7395aebd7b9722841d64dcf7433680020b6a8e421f851c16d5ba0c2182edf'
        'streamline/sl.common.dll' = '38eea3b4209afc455636ea372b5933d65fcc13becec6c84d101dcfc4d8648f75'
        'streamline/sl.dlss_g.dll' = '3ed9538df724993bea8a050195a6a78b9c8c8a566d5b05ade477aab3c390e90f'
        'streamline/sl.reflex.dll' = '443577e869352436ff7ec8f4d9c90418d3e95368436ce219261e0f4f07a38122'
        'streamline/sl.pcl.dll' = '5698c38e722318681f215c9fe68e45b9bedd51378acc699d8eee26e961e57770'
        'streamline/nvngx_dlssg.dll' = '8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7'
        'streamline/license.txt' = '7b6f23e7d6f3ad6292f9308d2b42cdc3d82ae4e9b2abb55f230279d83bedd43d'
        'streamline/3rd-party-licenses.md' = 'cb251639994465f31d2178c16acedf1ff4f9cef1c370a09782ed36d4c86c1dca'
        'streamline/nvngx_dlss.license.txt' = '3027f23ca5a46dd9cb8183fbd522983a86f64d7daac5982912bf9f214671f294'
        'streamline/reflex.license.txt' = 'ebf83c07fb3b2939908c3795d887afde3161c89a28ba391724efc784ce1bdabe'
        'fsr/amd_fidelityfx_loader_dx12.dll' = 'E2191D3C0828BE45EB8AFFD4E3EC0378F2293ADC345B772A7170EDCF3B021ECB'
        'fsr/amd_fidelityfx_upscaler_dx12.dll' = 'AAD4FCCCCB29084A655F9A4F9F613BD22C8C03FB4A0F8840148CC6543B4CCACE'
        'fsr/amd_fidelityfx_framegeneration_dx12.dll' = 'E6843252F58B0341A0D80F6A20BC0D840643EE95BC48C22CAC08745344577BB6'
        'fsr/license.md' = '32357259B965D6A8001E9E508BA60EDA6034027C5923A7D226FFBAFF813C2BFB'
        'xess/libxess.dll' = '251659dd84a3e84de67c886a4186e01f3eca49b00641906fe38bb6b807e5d5b7'
        'xess/libxess_fg.dll' = 'ec5e0c65e075570c6ede72618bb666d0be0c2e10b2ea9762c0fe8cb8e375ab27'
        'xess/libxell.dll' = 'd2030dcd694fda8f2ec7e044b13e6db8f0b56d4ba9113a5efad334e3f3ded8c7'
        'xess/LICENSE.txt' = '784be42c39a4a4d03cf85d88e15e59d75828fca773ce45b8dbfffbd7eaf208df'
    }
    $output = [IO.Compression.ZipFile]::Open($Destination,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $files.GetEnumerator()) {
            $path = Join-Path $Source $entry.Key
            if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.Value) {
                throw "Vodka runtime SHA-256 mismatch for $($entry.Key)"
            }
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($output,$path,$entry.Key,[IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $output.Dispose() }
}

function New-VodkaChineseBundle([string]$Original,[string]$Executable,[string]$Destination) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.File]::Copy($Original,$Destination)
    $zip = [IO.Compression.ZipFile]::Open($Destination,[IO.Compression.ZipArchiveMode]::Update)
    try {
        $zip.GetEntry('vodka.exe').Delete()
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip,$Executable,'vodka.exe',[IO.Compression.CompressionLevel]::Optimal)
    } finally { $zip.Dispose() }
}

$outputDir = Split-Path -Parent $Output
$null = New-Item -ItemType Directory -Path $outputDir -Force
$compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files = @(Get-ChildItem -Path "$root\src\*.cs" | ForEach-Object FullName)
$compilerArgs = @(
    '/nologo','/target:winexe','/platform:x64','/codepage:65001','/optimize+',
    '/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.IO.Compression.dll',
    "/win32icon:$root\assets\kim.ico","/win32manifest:$root\src\app.manifest","/out:$Output"
)
$vodkaStaging = Join-Path ([IO.Path]::GetTempPath()) ('kim-vodka-runtimes-' + [Guid]::NewGuid().ToString('N') + '.zip')
$vodkaChineseStaging = Join-Path ([IO.Path]::GetTempPath()) ('kim-vodka-zh-' + [Guid]::NewGuid().ToString('N') + '.zip')
$menuStaging = Join-Path ([IO.Path]::GetTempPath()) ('kim-menu-'+[guid]::NewGuid().ToString('N')+'.zip')
$nrStaging = Join-Path ([IO.Path]::GetTempPath()) ('kim-neural-' + [Guid]::NewGuid().ToString('N') + '.zip')
try {
    if ((Get-FileHash -LiteralPath $NeuralModel -Algorithm SHA256).Hash -ne '2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F') { throw 'Unexpected NVIDIA model' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($nrStaging, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$NeuralModel,'nvngx_dlssnr.dll',[IO.Compression.CompressionLevel]::Optimal)
        foreach ($notice in 'RTX-Remix-LICENSE.txt','NVIDIA-RTX-SDK-LICENSE.txt') {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path "$root\assets" $notice),$notice)
        }
    } finally { $archive.Dispose() }
    New-VodkaRuntimeBundle $VodkaRuntimes $vodkaStaging
    New-VodkaChineseBundle $VodkaPackage $VodkaChineseExecutable $vodkaChineseStaging
    New-MenuResources $MenyooPackage $menuStaging
    $mods = @("/resource:$menuStaging,menyoo431.zip","/resource:$KerosenePackage,kerosene-larp.zip")
    $vodka = @("/resource:$vodkaChineseStaging,vodka-win64.zip","/resource:$vodkaStaging,vodka-runtimes.zip")
    & $compiler "/resource:$nrStaging,neural-model.zip" @compilerArgs @embedded @mods @vodka @files
    if ($LASTEXITCODE -ne 0) { throw 'Kim compilation failed' }
} finally {
    if(Test-Path -LiteralPath $menuStaging){Remove-Item -LiteralPath $menuStaging}
    if (Test-Path -LiteralPath $nrStaging) { Remove-Item -LiteralPath $nrStaging }
    if (Test-Path -LiteralPath $vodkaStaging) { Remove-Item -LiteralPath $vodkaStaging }
    if (Test-Path -LiteralPath $vodkaChineseStaging) { Remove-Item -LiteralPath $vodkaChineseStaging }
}
Get-FileHash -LiteralPath $Output -Algorithm SHA256
