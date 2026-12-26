# Makes the copy of the game that the bot plays, and proves that it can send nothing out: no achievements, statistics,
# scores or lobbies to Steam, no activity to Discord, no web requests. Gives back the copy's folder, or throws.
param([Parameter(Mandatory)][string]$Install, [Parameter(Mandatory)][string]$Bot)
$ErrorActionPreference = 'Stop'

# The only ways out of the game's own code. The copy is made without them, so a call to them can't reach anybody.
$waysOut = 'steam_api64.dll', 'steam_api.dll', 'steamclient64.dll', 'steamclient.dll', 'discord_game_sdk.dll'

# The game whose code was read for this. After an update: look for new calls out in the game's code, and for
# UnityConnectSettings (Unity's own statistics and crash reports, which this game is built without) in
# globalgamemanagers; then put the new sums here.
$read = [ordered]@{
    'Managed/Assembly-CSharp.dll' = '5F7DB5538B78DC408845A3002907619785AC9F9C6B6059D13DC9A602D9B65731'
    'Managed/Assembly-CSharp-firstpass.dll' = '9F933E1A070722DA0CBFA00CCFF6546DC51F22C02995F4DD5AC6512BE3ECDD82'
    'globalgamemanagers' = '7FD137F06F804676F067E8711D6279B22E597609ED557481EE9E4F55BD8316AC'
}

# Mods that name a way to the web in their code, and why each sends nothing. The host refuses web requests besides.
$readMods = @{
    'Live.Host.dll' = 'listens on this machine only'
    'LethalBots.dll' = 'plays sound files from its own folder'
    'MMHOOK_Facepunch.Steamworks.Win64.dll' = 'names of the Steam library to hook, no calls'
}

foreach ($file in $read.Keys)
{
    if ((Get-FileHash (Join-Path $Install "Lethal Company_Data/$file")).Hash -ne $read[$file])
    {
        throw "The game was updated ($file): what it sends out has to be read again before the bot plays it. See closed-game.ps1"
    }
}

$game = Join-Path $Bot 'game'
robocopy $Install $game /MIR /XF @waysOut /NJH /NJS /NDL /NFL /NP | Out-Null
if ($LASTEXITCODE -ge 8)
{
    throw "The game couldn't be copied to $game (robocopy $LASTEXITCODE)"
}
$global:LASTEXITCODE = 0

# Everywhere Windows looks for a library that isn't beside the game, too.
Get-ChildItem $game -Recurse -File -Include $waysOut | Remove-Item
$places = @([Environment]::SystemDirectory, $env:SystemRoot) + ($env:PATH -split ';' | Where-Object { $_ })
$found = @(Get-ChildItem $Bot -Recurse -File -Include $waysOut) + @(foreach ($place in $places) { foreach ($name in $waysOut) { Get-Item (Join-Path $place $name) -ErrorAction SilentlyContinue } })
if ($found.Count -gt 0)
{
    throw "The game could still reach Steam or Discord through $($found.FullName -join ', ')"
}
foreach ($needed in 'winhttp.dll', 'Lethal Company.exe')
{
    if (-not (Test-Path (Join-Path $game $needed)))
    {
        throw "$game has no $needed. Without the mod loader's winhttp.dll the mods that close the game don't load"
    }
}

$loader = Join-Path $Bot 'BepInEx'
$mods = @(Get-ChildItem (Join-Path $loader 'plugins'), (Join-Path $loader 'patchers') -Recurse -File -Filter '*.dll' -ErrorAction SilentlyContinue)
foreach ($mod in $mods)
{
    $text = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($mod.FullName))
    if ($text -match 'System\.Net|UnityWebRequest|discord_game_sdk|steam_api' -and -not $readMods.ContainsKey($mod.Name))
    {
        throw "The mod $($mod.Name) names a way out ($($Matches[0])): read what it sends, then add it to closed-game.ps1"
    }
}
if (-not ($mods | Where-Object Name -eq 'Live.Host.dll'))
{
    throw "Live control isn't in $loader; run publish.ps1 first. It is what refuses web requests"
}
return $game
