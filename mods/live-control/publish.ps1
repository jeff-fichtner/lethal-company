# Builds the live control mod and puts it into the bot's own mod folder (LC_BOT_GAME), making that folder first
# when it isn't there. The tools go in beside the ones in use, so a running game takes them with the reload_tools
# tool. The host and the protocol are loaded for good, so a change to those needs the game closed.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
. ../../read-env.ps1

$bot = Get-Setting 'LC_BOT_GAME'
$profileFolder = Get-Setting 'LC_PROFILE'
$loader = Join-Path $bot 'BepInEx'
if (-not (Test-Path (Join-Path $loader 'core/BepInEx.dll')))
{
    New-Item -ItemType Directory -Force $loader | Out-Null
    Copy-Item (Join-Path $profileFolder 'BepInEx/core') $loader -Recurse
}
$config = Join-Path $loader 'config/BepInEx.cfg'
if (-not (Test-Path $config))
{
    # The game removes the mod loader's object at its first scene unless the loader hides it.
    New-Item -ItemType Directory -Force (Split-Path $config) | Out-Null
    "[Chainloader]`nHideManagerGameObject = true" | Set-Content $config
}

# Each build of the tools has its own name: the game's runtime gives back the library it has when a name comes twice.
$build = Get-Date -Format 'yyyyMMddHHmmss'
# The commit stands in the build, so that a counted game can tell what it ran on.
$commit = git rev-parse HEAD
if (git status --porcelain -- .)
{
    $commit += '-changed'
}
$stamp = "-p:InformationalVersion=$commit", '-p:IncludeSourceRevisionInInformationalVersion=false'
dotnet build src/Live.Host -c Release --nologo -v q @stamp
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet build src/Live.Tools -c Release --nologo -v q -p:ToolsBuild=$build @stamp
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$plugin = Join-Path $loader 'plugins/live-control'
$tools = Join-Path $loader 'live-control-tools'
New-Item -ItemType Directory -Force $plugin, $tools | Out-Null

$hostChanged = $false
foreach ($file in 'Live.Host.dll', 'Live.Protocol.dll')
{
    $from = "src/Live.Host/bin/Release/$file"
    $to = Join-Path $plugin $file
    if ((Test-Path $to) -and (Get-FileHash $from).Hash -eq (Get-FileHash $to).Hash)
    {
        continue
    }
    if (Test-Path $to)
    {
        # A running game keeps its file open: that one can't be overwritten, but it can be moved aside.
        Get-ChildItem $plugin -Filter "$file.*.old" | Remove-Item -ErrorAction SilentlyContinue
        Move-Item $to "$to.$build.old"
    }
    Copy-Item $from $to
    $hostChanged = $true
}

[ordered]@{
    port = [int](Get-Setting 'LC_LIVE_PORT')
    token = Get-Setting 'LC_LIVE_TOKEN'
    toolsFolder = $tools
    savesFolder = Join-Path $bot 'saves'
} | ConvertTo-Json | Set-Content (Join-Path $plugin 'live.json')

Copy-Item "src/Live.Tools/bin/Release/Live.Tools$build.dll", "src/Live.Tools/bin/Release/Live.Tools$build.pdb" $tools
Remove-Item 'src/Live.Tools/bin/Release/Live.Tools2*'
Get-ChildItem $tools -Filter 'Live.Tools*' | Sort-Object Name -Descending | Select-Object -Skip 6 | Remove-Item

Write-Host "Published tools $build to $loader"
if ($hostChanged)
{
    Write-Host 'The host changed: it is in use from the next start of the game.'
}
else
{
    Write-Host 'The host is unchanged: reload_tools takes the new tools into a running game.'
}
