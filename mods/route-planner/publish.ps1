# Builds the route planner and puts it into the bot's own mod folder (LC_BOT_GAME). The game loads it at its next start.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
. ../../read-env.ps1

$plugins = Join-Path (Get-Setting 'LC_BOT_GAME') 'BepInEx/plugins'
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

$folder = Join-Path $plugins 'route-planner'
New-Item -ItemType Directory -Force $folder | Out-Null
Copy-Item src/Route.Planner/bin/Release/Route.Planner.dll $folder
Write-Host "Published the route planner to $folder"
