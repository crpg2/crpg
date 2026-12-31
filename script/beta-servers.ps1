<#
.SYNOPSIS
Turns the beta game servers on or off, or shows them. The production servers are never touched.

.DESCRIPTION
They are off by default. Turned off, a server closes at the end of its round, leaves the server list and stays off, also
after a restart of Windows or a deployment. Turned on, it runs the last version deployed by patch.ps1 -Beta.

.EXAMPLE
.\script\beta-servers.ps1
Shows which servers are on and how many players they have.

.EXAMPLE
.\script\beta-servers.ps1 -On -Only a, g

.EXAMPLE
.\script\beta-servers.ps1 -Off
#>
[CmdletBinding(DefaultParameterSetName = "Status")]
param(
    [Parameter(Mandatory, ParameterSetName = "On")][switch]$On,
    [Parameter(Mandatory, ParameterSetName = "Off")][switch]$Off,
    # Letters of the servers: a battle, c training ground, e DTV, g captain. All of them by default.
    [Parameter(ParameterSetName = "On")][Parameter(ParameterSetName = "Off")][ValidatePattern("^[a-z]$")][string[]]$Only = @(),
    [string]$WslDistro = "crpg"
)

$ErrorActionPreference = "Stop"

$state = $PSCmdlet.ParameterSetName.ToLowerInvariant()
$previousWslEnv = $env:WSLENV
$env:CRPG_REPO_PATH = Split-Path -Parent $PSScriptRoot
$env:WSLENV = "${previousWslEnv}:CRPG_REPO_PATH/p".TrimStart(":")
# Without double quotes, that Windows PowerShell removes. The empty IFS keeps the paths with spaces in one piece.
$bash = 'set -e; IFS=; cd $CRPG_REPO_PATH/deploy; ' +
    'export SSH_AUTH_SOCK=${SSH_AUTH_SOCK:-$HOME/.ssh/agent.sock}; ' +
    'if ! ssh-add -l > /dev/null 2>&1; then unset SSH_AUTH_SOCK; eval $(ssh-agent -s) > /dev/null; trap ''ssh-agent -k > /dev/null'' EXIT; ssh-add; fi; ' +
    'export ANSIBLE_CONFIG=./ansible.cfg ANSIBLE_VAULT_PASSWORD_FILE=$CRPG_REPO_PATH/deploy/secret-beta; ' +
    'ansible-playbook -i inventories/beta beta-servers.yml -e crpg_switch=$1 -e crpg_switch_names=$2'
try {
    wsl -d $WslDistro --cd "~" --exec bash -c $bash beta-servers $state ($Only -join ",")
    if ($LASTEXITCODE -ne 0) {
        throw "The beta servers could not be reached or changed, see above"
    }
} finally {
    $env:WSLENV = $previousWslEnv
    Remove-Item Env:CRPG_REPO_PATH
}
