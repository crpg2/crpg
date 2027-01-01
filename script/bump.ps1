<#
.SYNOPSIS
Bumps the version of the mod on the latest master, tags it and pushes both.

.DESCRIPTION
It leaves master checked out, on the tagged commit, so that patch.ps1 can deploy it.

.EXAMPLE
.\script\bump.ps1 1.5.7.137
#>
param(
    # <Bannerlord version>.<cRPG version>
    [Parameter(Mandatory)][ValidatePattern('^v?\d+\.\d+\.\d+\.\d+$')][string]$Version
)

$ErrorActionPreference = "Stop"

$repoPath = Split-Path -Parent $PSScriptRoot
$Version = $Version.TrimStart("v")
$bannerlordVersion, $crpgVersion = $Version -split '\.(?=\d+$)'
$tag = "v$crpgVersion"

function Invoke-Git {
    git @args
    if ($LASTEXITCODE -ne 0) {
        throw "'git $args' failed with exit code $LASTEXITCODE"
    }
}

function Set-Version([string]$File, [string]$Pattern, [string]$Value) {
    $path = Join-Path $repoPath $File
    $content = [IO.File]::ReadAllText($path)
    if ($content -notmatch $Pattern) {
        throw "$File has nothing that matches $Pattern"
    }
    $hasBom = [IO.File]::ReadAllBytes($path)[0] -eq 0xEF
    [IO.File]::WriteAllText($path, ($content -replace $Pattern, $Value), [Text.UTF8Encoding]::new($hasBom))
}

Push-Location $repoPath
try {
    if (git status --porcelain) {
        throw "There are uncommitted changes"
    }
    Invoke-Git fetch -q --tags origin
    if ((git branch --show-current) -ne "master") {
        Invoke-Git switch -q master
    }
    Invoke-Git pull -q --ff-only origin master
    $masterCommit = git rev-parse origin/master
    if ((git rev-parse HEAD) -ne $masterCommit) {
        git --no-pager log --oneline "origin/master..HEAD" | Out-Host
        throw "These commits of master are not pushed"
    }

    $props = [IO.File]::ReadAllText((Join-Path $repoPath "src\Directory.Build.props"))
    $currentVersion = [regex]::Match($props, '<Version>([\d.]+)</Version>').Groups[1].Value
    # The tag only has the cRPG version, so it has to increase even when the Bannerlord version does.
    if ([version]$Version -le [version]$currentVersion -or [int]$crpgVersion -le ([version]$currentVersion).Revision) {
        throw "$Version is not after $currentVersion. The last number has to increase too."
    }
    if (git tag --list $tag) {
        throw "The tag $tag already exists"
    }

    try {
        Set-Version "src\Directory.Build.props" '(?<=<Version>)[\d.]+(?=</Version>)' $Version
        foreach ($subModule in "src\Module.Server\SubModule.xml", "src\Module.Editor\SubModule.xml") {
            Set-Version $subModule '(?<=<Version value="v)[\d.]+(?=")' $Version
            Set-Version $subModule '(?<=DependentVersion="v)[\d.]+(?=")' $bannerlordVersion
        }
        git --no-pager diff -U0 | Out-Host
        Invoke-Git commit -q -a -m "mod: bump version v$Version"
        Invoke-Git tag $tag
        Invoke-Git push -q --atomic origin master "refs/tags/$tag"
    } catch {
        if (git tag --list $tag) {
            git tag -d $tag | Out-Null
        }
        git reset -q --hard $masterCommit
        throw
    }

    Write-Host "`nv$Version is tagged $tag and pushed. Deploy it with .\script\patch.ps1 -Production, or -Beta for beta" -ForegroundColor Green
} finally {
    Pop-Location
}
