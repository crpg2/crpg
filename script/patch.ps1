<#
.SYNOPSIS
Builds the mod in Release and deploys it from WSL.

.DESCRIPTION
Beta gets the commit checked out, that has to be on master. For production, the version has to be bumped, committed, tagged
v<cRPG version> and pushed before: only a tagged commit is deployed, so that a version is always the same build. If master
moved on since, check out the tag.

Put the new or changed assets in the cRPG folders of the client and server before running it, see doc/update-mod.md.

It exports the items and thumbnails first, by building the mod in Debug and starting the game, which needs Steam. It stops
if items.json is not up to date.

.EXAMPLE
.\script\patch.ps1 -Beta

.EXAMPLE
.\script\patch.ps1 -Beta -ModOnly

.EXAMPLE
.\script\patch.ps1 -Production
#>
param(
    [Parameter(Mandatory, ParameterSetName = "Beta")][switch]$Beta,
    [Parameter(Mandatory, ParameterSetName = "Production")][switch]$Production,
    # Only the mod and the game servers: leaves the website, the API and the launcher as they are, and doesn't export the items.
    [switch]$ModOnly,
    # Does everything except deploying, also for a commit that is not tagged.
    [switch]$CheckOnly,
    [string[]]$AnsibleArgs = @(),
    [string]$WslDistro = "crpg",
    # Relative to the home folder of the distro. Cloned if it doesn't exist.
    [string]$WslClone = "crpg-deploy"
)

$ErrorActionPreference = "Stop"

$repoPath = Split-Path -Parent $PSScriptRoot
$target = if ($Beta) { "beta" } else { "production" }
$websiteUrl = if ($Beta) { "https://namidaka.fr" } else { "https://c-rpg.eu" }

function Invoke-Native([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "'$Command $($Arguments -join " ")' failed with exit code $LASTEXITCODE"
    }
}

function Invoke-Export {
    Write-Host "Exporting the items and thumbnails" -ForegroundColor Cyan
    Invoke-Native dotnet ("build", "src/Module.Client", "-c", "Debug", "--nologo", "-v", "minimal")
    # The thumbnails need all the asset packages.
    Invoke-InClone (@("python3", "$WslClone/script/fetch_assets.py", "client"))
    & (Join-Path $PSScriptRoot "exporter.ps1") -Export items, thumbnails
    if (git status --porcelain) {
        git --no-pager diff --stat | Out-Host
        throw "The items were not exported before this version. Review and commit the files above, then bump the version again."
    }
}

function Assert-ThumbnailsPresent {
    $itemsJson = [IO.File]::ReadAllText((Join-Path $repoPath "data\items.json"))
    $thumbnails = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    Get-ChildItem (Join-Path $repoPath "src\WebUI\public\items") -Filter *.webp -ErrorAction SilentlyContinue |
        ForEach-Object { [void]$thumbnails.Add($_.BaseName) }
    $missing = @([regex]::Matches($itemsJson, '"baseId":\s*"([^"]+)"') | ForEach-Object { $_.Groups[1].Value } |
        Select-Object -Unique | Where-Object { -not $thumbnails.Contains($_) })
    if ($missing.Count -gt 0) {
        throw "$($missing.Count) items have no thumbnail in src/WebUI/public/items: $(($missing | Select-Object -First 10) -join ", ")"
    }
}

function Get-Version {
    $versions = @(
        @("src\Directory.Build.props", '<Version>([\d.]+)</Version>'),
        @("src\Module.Server\SubModule.xml", '<Version value="v([\d.]+)"'),
        @("src\Module.Editor\SubModule.xml", '<Version value="v([\d.]+)"')
    ) | ForEach-Object { [regex]::Match([IO.File]::ReadAllText((Join-Path $repoPath $_[0])), $_[1]).Groups[1].Value }
    if (@($versions | Select-Object -Unique).Count -ne 1 -or $versions[0] -notmatch '^\d+\.\d+\.\d+\.\d+$') {
        throw "The versions of Directory.Build.props, Module.Server/SubModule.xml and Module.Editor/SubModule.xml differ: $($versions -join ", ")"
    }
    return $versions[0]
}

function Assert-Tagged([string]$Tag) {
    $taggedCommit = git rev-parse -q --verify "refs/tags/$Tag^{commit}"
    if (-not $taggedCommit) {
        throw "The tag $Tag doesn't exist. Tag the commit that bumps the version and push the tag."
    }
    if ($taggedCommit -ne (git rev-parse HEAD)) {
        git --no-pager log --oneline "$Tag..HEAD" | Out-Host
        throw "These commits are not in $Tag. Bump the version and tag it to deploy them, or check out $Tag."
    }
    if (-not (git ls-remote origin "refs/tags/$Tag")) {
        throw "The tag $Tag is not pushed"
    }
}

function Test-LauncherChanged {
    $version = [IO.File]::ReadAllText((Join-Path $repoPath "src\Launcher\LauncherVersion.txt")).Trim()
    $liveVersion = [Net.WebClient]::new().DownloadString("$websiteUrl/LauncherVersion.txt").Trim()
    return $version -ne $liveVersion
}

# The builds never delete what a previous version or another branch left. The local configurations and logs of the server
# are not in these folders.
function Clear-BuildOutput {
    foreach ($folder in "bin", "GUI", "ModuleData", "Sounds") {
        foreach ($gamePath in $env:MB_CLIENT_PATH, $env:MB_SERVER_PATH) {
            $path = Join-Path $gamePath "Modules\cRPG\$folder"
            if (Test-Path -LiteralPath $path) {
                Remove-Item -LiteralPath $path -Recurse -Force
            }
        }
    }
}

function Update-WslClone([string]$Commit) {
    wsl -d $WslDistro --cd "~" -- test -d "$WslClone/.git"
    if ($LASTEXITCODE -ne 0) {
        Invoke-InClone ("git", "clone", "-q", "https://github.com/crpg2/crpg", $WslClone)
    }
    Invoke-InClone ("git", "-C", $WslClone, "fetch", "-q", "origin")
    Invoke-InClone ("git", "-C", $WslClone, "checkout", "-q", "--detach", $Commit)
}

function Invoke-InClone([string[]]$Arguments) {
    # /p converts the Windows paths to WSL paths.
    $previousWslEnv = $env:WSLENV
    $env:CRPG_REPO_PATH = $repoPath
    $env:WSLENV = "${previousWslEnv}:MB_CLIENT_PATH/p:MB_SERVER_PATH/p:CRPG_REPO_PATH/p".TrimStart(":")
    try {
        # In an array, PowerShell 7.5 replaces ~ by the home folder of Windows.
        wsl -d $WslDistro --cd "~" -- @Arguments
        if ($LASTEXITCODE -ne 0) {
            throw "'$($Arguments -join " ")' failed in WSL with exit code $LASTEXITCODE"
        }
    } finally {
        $env:WSLENV = $previousWslEnv
        Remove-Item Env:CRPG_REPO_PATH
    }
}

if (-not $env:MB_CLIENT_PATH -or -not $env:MB_SERVER_PATH) {
    throw "MB_CLIENT_PATH and MB_SERVER_PATH must be set to the Bannerlord client and server folders"
}

Push-Location $repoPath
try {
    Invoke-Native git ("fetch", "-q", "--tags", "origin")
    if (git status --porcelain) {
        throw "There are uncommitted changes"
    }
    git merge-base --is-ancestor HEAD origin/master
    if ($LASTEXITCODE -ne 0) {
        throw "The current commit is not on origin/master"
    }

    $version = Get-Version
    $tag = "v$($version.Split(".")[-1])"
    if ($Production -and -not $CheckOnly) {
        Assert-Tagged $tag
    }

    $launcherChanged = -not $ModOnly -and (Test-LauncherChanged)
    Write-Host "`nVersion:  v$version"
    Write-Host "Launcher: $(if ($launcherChanged) { "new version" } else { "unchanged" })"
    Write-Host "Target:   $target ($websiteUrl)`n"

    $deployArgs = @()
    if ($Beta) {
        $deployArgs += "-e", "crpg_publish_mod=true"
    }

    if (-not $CheckOnly -and (Read-Host "Type '$target' to build and deploy") -cne $target) {
        Write-Host "Cancelled."
        return
    }

    Update-WslClone (git rev-parse HEAD)
    if (-not $ModOnly) {
        Invoke-Export
        Assert-ThumbnailsPresent
    }

    Clear-BuildOutput
    Invoke-Native dotnet ("build", "src/Module.Client", "-c", "Release", "--nologo", "-v", "minimal")
    Invoke-Native dotnet ("build", "src/Module.Server", "-c", "Release", "--nologo", "-v", "minimal")
    if ($launcherChanged) {
        Invoke-Native dotnet ("publish", "src/Launcher", "-c", "Release", "-r", "win-x64", "--nologo", "-v", "minimal")
    }

    # In production, the tag guarantees that a version already live is the same build. A beta doesn't need a new version.
    $deployArgs += "-e", "crpg_allow_same_version=true"
    if (-not $launcherChanged) {
        $deployArgs += "--skip-tags", "crpg-launcher"
    }
    if ($ModOnly) {
        # TODO: add crpg-game-server-linux when the Linux servers are back, see inventories/production/hosts.
        $deployArgs += "--tags", "crpg-game-client,crpg-game-server-win"
    }
    $playbook = if ($CheckOnly) { "checks.yml" } else { "playbook.yml" }
    Invoke-InClone (@("bash", "$WslClone/script/deploy.sh", $target, $playbook) + $deployArgs + $AnsibleArgs)
    if ($CheckOnly) {
        Write-Host "`nv$version can be deployed to $target." -ForegroundColor Green
        return
    }

    Write-Host "`nv$version is deployed to $target." -ForegroundColor Green
    if ($Production) {
        Write-Host "Write the patch notes: https://github.com/crpg2/crpg/releases/new?tag=$tag"
    }
} finally {
    Pop-Location
}
