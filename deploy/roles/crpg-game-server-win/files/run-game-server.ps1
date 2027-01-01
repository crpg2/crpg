# Runs a game server and restarts it when it stops, except during an update or once switched off. Deployed by Ansible: the
# changes made here are lost.
param([Parameter(Mandatory)][string]$Name)

$logPath = "$env:ProgramData\Mount and Blade II Bannerlord\logs"

function Test-Boost {
    $boost = $boosts[$Name]
    if (-not $boost) {
        return $false
    }
    $now = [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId([DateTime]::UtcNow, $timeZone)
    $endsNextDay = $boost.End -lt $boost.Start
    if ($endsNextDay -and $now.TimeOfDay -lt $boost.End) {
        return $now.AddDays(-1).DayOfWeek -eq $boost.Day
    }
    return $now.DayOfWeek -eq $boost.Day -and $now.TimeOfDay -ge $boost.Start -and ($endsNextDay -or $now.TimeOfDay -lt $boost.End)
}

# The game writes its command line at the start of its log, so the token is erased before the log is kept or shared.
function Save-Log([string]$Name, [string]$CopyName) {
    $path = "$logPath\$Name.txt"
    if (-not (Test-Path -LiteralPath $path)) {
        return
    }
    $encoding = [Text.Encoding]::GetEncoding(28591)
    $stream = [IO.File]::Open($path, "Open", "ReadWrite")
    try {
        $start = [byte[]]::new([Math]::Min($stream.Length, 4MB))
        [void]$stream.Read($start, 0, $start.Length)
        $start = $encoding.GetBytes($encoding.GetString($start).Replace($token, "*" * $token.Length))
        $stream.Position = 0
        $stream.Write($start, 0, $start.Length)
    } finally {
        $stream.Dispose()
    }
    Copy-Item -LiteralPath $path -Destination "$logPath\$CopyName.txt"
}

while ($true) {
    . "$PSScriptRoot\settings.ps1"
    if ((Test-Path "$PSScriptRoot\updating") -or ($hasSwitch -and -not (Test-Path "$PSScriptRoot\on\$Name")) -or -not $ports[$Name]) {
        break
    }

    $instance = "$instancePrefix$Name"
    $env:CRPG_INSTANCE = $instance
    $Host.UI.RawUI.WindowTitle = $instance
    $isBoosted = Test-Boost
    $config = if ($isBoosted) { "$Name-boosted" } else { $Name }
    Write-Host "$(Get-Date): starting $instance with $config.txt"
    Copy-Item -LiteralPath "$PSScriptRoot\configs\$config.txt" -Destination "$serverPath\Modules\cRPG\$Name.txt"
    $binPath = "$serverPath\bin\Win64_Shipping_Server"
    $process = Start-Process -WorkingDirectory $binPath -FilePath "$binPath\DedicatedCustomServer.Starter.exe" -PassThru `
        -ArgumentList "_MODULES_*Native*Multiplayer*cRPG*_MODULES_", "/dedicatedcustomserverconfigfile", "..\cRPG\$Name.txt",
            "/DisableErrorReporting", "/port $($ports[$Name])", "/no_watchdog", "/tickrate 240", "use_parent_console",
            "/dedicatedcustomserverauthtoken", $token
    # The exit code is only available if the handle was read while the process was running.
    [void]$process.Handle
    while (-not $process.WaitForExit(30000)) {
        if ((Test-Boost) -ne $isBoosted) {
            # The server closes at the end of the round, then starts again with the other configuration.
            [void](& "$PSScriptRoot\Invoke-GameServer.ps1" -ServerPath $serverPath -InstancePrefix $instancePrefix -Names $Name `
                -Command crpg_restart)
        }
    }
    Write-Host "$(Get-Date): $instance stopped with exit code $($process.ExitCode)"

    $logName = "$instance-$(Get-Date -Format yyyy-MM-ddTHH.mm.ss)"
    Save-Log "rgl_log_$($process.Id)" $logName
    Save-Log "rgl_log_errors_$($process.Id)" "$logName-errors"
    Start-Sleep -Seconds 5
}
