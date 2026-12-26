# Starts the bot's game: a copy of the installed game that can send nothing out, with the bot's own mods and saves, in a
# window that doesn't take the keyboard. Refuses when that isn't proven, or when less than 4 GB of memory would stay
# free. Waits until its live control answers. With -Show, the window comes to the front for a person to play; with
# -Check, everything is looked at and nothing started.
param([switch]$Show, [switch]$Check)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/../../read-env.ps1
. $PSScriptRoot/game-watch.ps1

# Gigabytes: the most the game was seen to take, with a moon loaded and all the bot's mods, and what stays free beside it.
$gameTakes = 2.9
$staysFree = 4

$install = Get-Setting 'LC_INSTALL'
$bot = Get-Setting 'LC_BOT_GAME'
$port = Get-Setting 'LC_LIVE_PORT'
if (Get-Process 'Lethal Company' -ErrorAction SilentlyContinue)
{
    throw 'Lethal Company is already running; close it first'
}
$preloader = Join-Path $bot 'BepInEx/core/BepInEx.Preloader.dll'
if (-not (Test-Path $preloader))
{
    throw "There is no mod loader in $bot; run publish.ps1 first"
}

$copy = & $PSScriptRoot/closed-game.ps1 -Install $install -Bot $bot
Write-Host "Closed: $copy has no way to Steam or Discord"
if ($Check)
{
    exit 0
}
$free = Get-FreeGigabytes
if ($free -lt $gameTakes + $staysFree)
{
    throw ('Only {0:0.0} GB of memory is free: the game takes about {1} and {2} are to stay free' -f $free, $gameTakes, $staysFree)
}

$arguments = @(
    '--doorstop-enable', 'true',
    '--doorstop-target', "`"$($preloader.Replace('/', '\'))`"",
    '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720',
    '-logFile', "`"$(Join-Path $bot 'unity.log')`"")
# The folder the live control writes recorded ways to.
$env:LC_TRAILS = Join-Path $PSScriptRoot 'trails'
$game = Start-Process (Join-Path $copy 'Lethal Company.exe') -ArgumentList $arguments -WorkingDirectory $copy -WindowStyle ($Show ? 'Normal' : 'Minimized') -PassThru
$game.PriorityClass = 'BelowNormal'
$game.Id | Set-Content (Join-Path $bot 'pid.txt')
$log = Join-Path $bot 'watch.log'
Start-Process pwsh -ArgumentList '-NoProfile', '-File', "`"$PSScriptRoot/watch-bot-game.ps1`"", '-Id', $game.Id, '-Log', "`"$log`"" -WindowStyle Hidden

foreach ($second in 1..120)
{
    Start-Sleep -Seconds 1
    if ($game.HasExited)
    {
        throw "The game closed by itself after $second seconds (exit code $($game.ExitCode)); see $bot\watch.log and unity.log"
    }
    try
    {
        $health = Invoke-RestMethod "http://127.0.0.1:$port/health" -TimeoutSec 2
        if (-not $health.nothingOut)
        {
            Stop-Process -Id $game.Id -Force
            throw 'The game answered without its web requests closed; it is stopped. Run publish.ps1'
        }
        Write-Host "Running as process $($game.Id) after $second seconds: $($health | ConvertTo-Json -Compress)"
        exit 0
    }
    catch [System.Net.Http.HttpRequestException], [System.Threading.Tasks.TaskCanceledException], [System.TimeoutException]
    {
        continue
    }
}
Stop-Process -Id $game.Id -Force
throw "The live control didn't answer within 120 seconds, so the game is stopped; see $bot\BepInEx\LogOutput.log"
