<#
.SYNOPSIS
Prepares a Windows machine for the deployment of the game servers.

.DESCRIPTION
Run it on the machine, in PowerShell as an administrator. It installs the SSH server of Windows, creates the ansible user
and only allows SSH keys. The deployment installs everything else. It writes a log next to it, and can be run again, for
example to add another key.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File .\setup-game-server.ps1
#>
#Requires -RunAsAdministrator
param([string]$PublicKey)

$ErrorActionPreference = "Stop"
[void](Start-Transcript "$PSScriptRoot\setup-game-server.log")
trap {
    Write-Host "`nSTOPPED: $_" -ForegroundColor Red
    [void](Stop-Transcript)
    break
}

$sshPath = "$env:ProgramData\ssh"
$capabilityName = "OpenSSH.Server~~~~0.0.1.0"

while ($PublicKey -notmatch "^(ssh-ed25519|ssh-rsa|ecdsa-sha2-nistp\d+) [A-Za-z0-9+/]{60,}=*( .*)?$") {
    $PublicKey = "$(Read-Host "SSH public key of the PC that deploys, one line that starts with ssh-ed25519 or ssh-rsa")".Trim()
}

Write-Host "[1/5] SSH server of Windows" -ForegroundColor Cyan
if (-not (Get-Service sshd -ErrorAction Ignore)) {
    if (Test-Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") {
        throw "Windows updates are waiting for a restart. Use Settings > Windows Update > Restart now: a normal restart skips them."
    }
    Write-Host "Installing it, this can take a few minutes"
    [void](Add-WindowsCapability -Online -Name $capabilityName)
    # Windows can report a success without creating the service.
    if (-not (Get-Service sshd -ErrorAction Ignore)) {
        throw "Windows didn't finish the installation: $((Get-WindowsCapability -Online -Name $capabilityName).State)"
    }
}
Set-Service sshd -StartupType Automatic
# The first start creates its configuration.
Start-Service sshd
[void](New-ItemProperty HKLM:\SOFTWARE\OpenSSH -Name DefaultShell -PropertyType String -Force `
    -Value "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe")

Write-Host "The service is $((Get-Service sshd).Status)"

Write-Host "[2/5] Firewall" -ForegroundColor Cyan
$rule = "OpenSSH-Server-In-TCP"
if (Get-NetFirewallRule -Name $rule -ErrorAction Ignore) {
    Set-NetFirewallRule -Name $rule -Enabled True -Profile Any -Action Allow
} else {
    [void](New-NetFirewallRule -Name $rule -DisplayName "OpenSSH Server" -Direction Inbound -Protocol TCP -LocalPort 22 -Action Allow)
}

Write-Host "Port 22 is allowed"

Write-Host "[3/5] User ansible" -ForegroundColor Cyan
if (-not (Get-LocalUser ansible -ErrorAction Ignore)) {
    # Nobody needs this password, only the SSH key is used.
    $password = ConvertTo-SecureString "$(New-Guid)-Aa1" -AsPlainText -Force
    [void](New-LocalUser ansible -Password $password -PasswordNeverExpires)
}
try {
    Add-LocalGroupMember -SID S-1-5-32-544 -Member ansible
} catch {
    if ($_.FullyQualifiedErrorId -notlike "MemberExists*") {
        throw
    }
}

Write-Host "It exists and is an administrator"

Write-Host "[4/5] SSH key" -ForegroundColor Cyan
$keysPath = "$sshPath\administrators_authorized_keys"
$keys = @(Get-Content $keysPath -ErrorAction Ignore | Where-Object { $_.Trim() })
if ($keys -notcontains $PublicKey) {
    Set-Content $keysPath ($keys + $PublicKey) -Encoding Ascii
}
# The SSH server ignores the file if other users can access it.
icacls.exe $keysPath /inheritance:r /grant "*S-1-5-32-544:F" "*S-1-5-18:F" | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Couldn't restrict the access to $keysPath"
}

Write-Host "$(@(Get-Content $keysPath).Count) key(s) allowed"

Write-Host "[5/5] Passwords refused, then a connection test" -ForegroundColor Cyan
$configPath = "$sshPath\sshd_config"
for ($i = 0; $i -lt 20 -and -not (Test-Path $configPath); $i++) {
    Start-Sleep -Milliseconds 500
}
$config = (Get-Content $configPath) -replace "^#?\s*PasswordAuthentication\s.*", "PasswordAuthentication no"
Set-Content $configPath $config -Encoding Ascii
Restart-Service sshd
$sshServer = (Get-CimInstance Win32_Service -Filter "Name = 'sshd'").PathName.Trim('"')
# Older versions need to know the connection to evaluate the rules of the configuration, and write warnings as errors.
$ErrorActionPreference = "Continue"
$settings = & $sshServer -T -C "user=ansible,host=localhost,addr=127.0.0.1" 2>$null
$ErrorActionPreference = "Stop"
if ($settings -notcontains "passwordauthentication no") {
    throw "Couldn't confirm that the SSH server refuses passwords. Check PasswordAuthentication in $configPath"
}


$client = [Net.Sockets.TcpClient]::new("127.0.0.1", 22)
$answer = [IO.StreamReader]::new($client.GetStream()).ReadLineAsync()
if (-not $answer.Wait(10000) -or $answer.Result -notlike "SSH-*") {
    throw "The SSH server doesn't answer on port 22"
}
$client.Dispose()
Write-Host "The SSH server answers: $($answer.Result)"

Write-Host "`nREADY. Disconnect from this machine without signing out: the servers run in this session." -ForegroundColor Green
[void](Stop-Transcript)
