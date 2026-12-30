# Builds the route planner and the route guide and puts both into the bot's own mod folder (LC_BOT_GAME). With
# -Player, only the guide, into the player's r2modman profile (LC_PROFILE). The game loads them at its next start.
param([switch]$Player)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
. ../../read-env.ps1

function Publish-Mod([string]$project, [string]$loader, [string]$name)
{
    $folder = Join-Path $loader "plugins/$name"
    New-Item -ItemType Directory -Force $folder | Out-Null
    Copy-Item "src/$project/bin/Release/$project.dll" $folder
    Write-Host "Published $project to $folder"
}

Get-Setting 'LC_INSTALL' | Out-Null
$botLoader = Join-Path (Get-Setting 'LC_BOT_GAME') 'BepInEx'
dotnet build src/Route.Guide -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($Player)
{
    $playerLoader = Join-Path (Get-Setting 'LC_PROFILE') 'BepInEx'
    if (-not (Test-Path (Join-Path $playerLoader 'core/BepInEx.dll')))
    {
        throw "LC_PROFILE has no BepInEx (the mod loader): $playerLoader"
    }
    Publish-Mod 'Route.Guide' $playerLoader 'route-guide'
    exit 0
}

$plugins = Join-Path $botLoader 'plugins'
function Find-Library([string]$name)
{
    $found = @(Get-ChildItem $plugins -Recurse -Filter $name)
    if ($found.Count -ne 1)
    {
        throw "Expected one $name under $plugins, found $($found.Count)"
    }
    return $found[0].FullName
}

dotnet build src/Route.Planner -c Release --nologo -v q "-p:LethalBotsLibrary=$(Find-Library 'LethalBots.dll')" "-p:CSyncLibrary=$(Find-Library 'com.sigurd.csync.dll')" "-p:NavMeshLibLibrary=$(Find-Library 'NavMeshLib.dll')"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Publish-Mod 'Route.Planner' $botLoader 'route-planner'
Publish-Mod 'Route.Guide' $botLoader 'route-guide'
