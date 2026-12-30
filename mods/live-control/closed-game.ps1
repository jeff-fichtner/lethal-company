# Makes the copy of the game that the bot plays, and proves two things: it can send nothing out (no achievements,
# statistics, scores or lobbies to Steam, no activity to Discord, no web requests), and it keeps its settings, log and
# saves apart from the player's. Gives back the copy's folder, or throws. With -Accept, the game's present files are
# written down as the ones that were read.
param([Parameter(Mandatory)][string]$Install, [Parameter(Mandatory)][string]$Bot, [switch]$Accept)
$ErrorActionPreference = 'Stop'

# The only ways out of the game's own code. The copy is made without them, so a call to them can't reach anybody.
$waysOut = 'steam_api64.dll', 'steam_api.dll', 'steamclient64.dll', 'steamclient.dll', 'discord_game_sdk.dll'
# Unity's crash reporter can upload what it writes, and outlives the game. NVIDIA's upscaling (DLSS) wakes a part of the
# graphics driver that asks NVIDIA's server for new settings; without its libraries the game draws without it.
$leftOut = $waysOut + 'UnityCrashHandler64.exe', 'NVUnityPlugin.dll', 'nvngx_dlss.dll'

# Unity names the folder in LocalLow and the key in the registry after the company. A name of the same length can stand
# in its place without moving anything else in the file.
$company = 'ZeekerssRBLX'
$botCompany = 'LethalBotRun'

# Mods and loader libraries that name a way out in their code, by the sum of the file that was read, and why each sends
# nothing. The host refuses web requests besides.
$readMods = @{
    '40E49BB314391CD7BDDC2644F8553EEBA92C194B940836B103DF16955C464E0C' = 'MonoMod.RuntimeDetour: looks a method of the web library up to find its address, calls none'
    '9D1495F147AC93C4F81F84538C1A326E8F8A6AEFC78D6289D798F3CE1162C5E9' = 'MonoMod.Utils: starts uname, on Linux and Mac only'
    '22D0ED164E740173CDF01F66B4ABFCB070B73C95846F857BCB9351826F817D6C' = 'FixPluginTypesSerialization: fetches symbols from Unity only for a version it has no addresses for; its settings are checked below'
    'B04B704C6E2F4F1CFE6464ABF2AAB7A52FB33A5F76BED7DCFF5DC2CDAB20D79D' = 'MMHOOK_Facepunch.Steamworks: names of the Steam library to hook, no calls'
    '444BDCAB000453D0627DA5E9BF566783983C20CF9FEF54E2B56E617B800275B0' = 'LethalBots: plays sound files from its own folder'
}
$namesAWayOut = 'System\.Net|UnityWebRequest|UnityEngine\.WWW|OpenURL|ProcessStartInfo|wininet|winhttp|ws2_32|discord_game_sdk|steam_api|steamclient'

# Everything of the game that runs or says what runs, with its sum. The mod loader's own settings are the player's.
function Get-Sums([string]$folder)
{
    $data = Join-Path $folder 'Lethal Company_Data'
    $files = @(Get-ChildItem $folder -File -Force | Where-Object Extension -In '.dll', '.exe') +
        @(Get-ChildItem $data -File -Force | Where-Object { $_.Extension -eq '.json' -or $_.Name -in 'globalgamemanagers', 'boot.config' }) +
        @(Get-ChildItem (Join-Path $data 'Managed'), (Join-Path $data 'Plugins'), (Join-Path $folder 'MonoBleedingEdge') -Recurse -File -Force)
    $sums = [Collections.Generic.SortedDictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($file in $files | Where-Object Name -NotIn $leftOut)
    {
        $sums[[IO.Path]::GetRelativePath($folder, $file.FullName).Replace('\', '/')] = (Get-FileHash $file.FullName).Hash
    }
    return , $sums
}

function Get-Latin([string]$file)
{
    return [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($file))
}

# Puts the bot's company in the player's place, wherever the file has it in this encoding.
function Set-Company([string]$file, [Text.Encoding]$encoding)
{
    $old = [Text.Encoding]::Latin1.GetString($encoding.GetBytes($company))
    $new = [Text.Encoding]::Latin1.GetString($encoding.GetBytes($botCompany))
    $text = Get-Latin $file
    if (-not $text.Contains($old))
    {
        throw "$file doesn't name $company, so the bot's settings can't be kept apart from the player's"
    }
    [IO.File]::WriteAllBytes($file, [Text.Encoding]::Latin1.GetBytes($text.Replace($old, $new)))
}

$game = Join-Path $Bot 'game'
$said = robocopy $Install $game /MIR /XF @leftOut /R:2 /W:1 /NJH /NJS /NDL /NFL /NP
if ($LASTEXITCODE -ge 8)
{
    throw "The game couldn't be copied to $game (robocopy $LASTEXITCODE): $($said -join ' ')"
}
$global:LASTEXITCODE = 0
Get-ChildItem $game -Recurse -File -Force -Include $leftOut | Remove-Item -Force

# The copy is compared, as it is what runs. After an update: look for new calls out in the game's code, and for
# UnityConnectSettings (Unity's own statistics and crash reports, which this game is built without) in
# globalgamemanagers; then run this with -Accept.
$readFile = Join-Path $PSScriptRoot 'read-game.txt'
$sums = Get-Sums $game
if ($Accept)
{
    $sums.GetEnumerator() | ForEach-Object { "$($_.Value)  $($_.Key)" } | Set-Content $readFile
}
$read = @{}
foreach ($line in Get-Content $readFile)
{
    $sum, $name = $line -split '  ', 2
    $read[$name] = $sum
}
$changed = @(@($sums.Keys) + @($read.Keys) | Sort-Object -Unique | Where-Object { $sums[$_] -ne $read[$_] })
if ($changed.Count -gt 0)
{
    throw "The game isn't the one that was read ($($changed.Count) files, the first $($changed[0])): what it sends out has to be read again before the bot plays it. See closed-game.ps1"
}

# Everywhere Windows looks for a library that isn't beside the game, too.
$places = @([Environment]::SystemDirectory, $env:SystemRoot) + ($env:PATH -split ';' | ForEach-Object { $_.Trim('"', ' ') } | Where-Object { $_ })
$found = @((Get-ChildItem $Bot -Recurse -File -Force -Include $waysOut).FullName) +
    @(foreach ($place in $places) { foreach ($name in $waysOut) { [IO.Path]::Combine($place, $name) } }) | Where-Object { $_ -and [IO.File]::Exists($_) }
if ($found)
{
    throw "The game could still reach Steam or Discord through $($found -join ', ')"
}
if (-not (Test-Path (Join-Path $game 'winhttp.dll')))
{
    throw "$game has no winhttp.dll. Without the mod loader's library the mods that close the game don't load"
}

Set-Company (Join-Path $game 'Lethal Company_Data/globalgamemanagers') ([Text.Encoding]::ASCII)
Set-Company (Join-Path $game 'Lethal Company_Data/app.info') ([Text.Encoding]::ASCII)

$loader = Join-Path $Bot 'BepInEx'
$hostBuilt = Join-Path $PSScriptRoot 'src/Live.Host/bin/Release/Live.Host.dll'
$hostUsed = Join-Path $loader 'plugins/live-control/Live.Host.dll'
if (-not (Test-Path $hostBuilt) -or -not (Test-Path $hostUsed) -or (Get-FileHash $hostBuilt).Hash -ne (Get-FileHash $hostUsed).Hash)
{
    throw "The live control in $loader isn't this build; run publish.ps1 first. It is what refuses web requests"
}
foreach ($mod in Get-ChildItem $loader -Recurse -File -Force -Filter '*.dll')
{
    $text = Get-Latin $mod.FullName
    if ($text.Contains([Text.Encoding]::Latin1.GetString([Text.Encoding]::Unicode.GetBytes($company))))
    {
        Set-Company $mod.FullName ([Text.Encoding]::Unicode)
        $text = Get-Latin $mod.FullName
    }
    # Without its zeros, text in two bytes a letter reads like text in one.
    $both = $text + $text.Replace("`0", '')
    if ($both.Contains($company))
    {
        throw "The mod $($mod.Name) names the player's own folder ($company) in a way closed-game.ps1 can't change"
    }
    if ($both -match $namesAWayOut -and $mod.FullName -ne (Get-Item $hostUsed).FullName -and -not $readMods.ContainsKey((Get-FileHash $mod.FullName).Hash))
    {
        throw "The mod $($mod.Name) names a way out ($($Matches[0])): read what it sends, then add its sum to closed-game.ps1"
    }
}
$symbols = Get-ChildItem (Join-Path $loader 'config') -Force -Filter '*FixPluginTypesSerialization*' | Select-String '^\s*(FunctionOffsetLookupType\s*=\s*PreferPdb|UnityVersionOverride\s*=\s*\S)'
if ($symbols)
{
    throw "$($symbols[0].Path) makes a mod fetch files from Unity's server ($($symbols[0].Line)); set it back"
}
return $game
