function Get-KimSaveData($game, $trainer, $scope) {
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $env:KIM_AMD_LAUNCHER
    $info.Arguments = '--amd-title "' + $game + '" ' + $trainer + ' ' + $scope
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $process = [Diagnostics.Process]::Start($info)
    try {
        $lines = $process.StandardOutput.ReadToEnd().TrimEnd().Split([char]10)
        $process.WaitForExit()
        $receipt = $lines[-1].TrimEnd()
        if ($process.ExitCode -eq 0 -and $receipt.StartsWith('OK|')) {
            return [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($receipt.Substring(3)))
        }
        if ($receipt.StartsWith('ERR|')) {
            throw [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($receipt.Substring(4)))
        }
        throw "Kim could not prepare the selected game (exit $($process.ExitCode))."
    } finally { $process.Dispose() }
}
