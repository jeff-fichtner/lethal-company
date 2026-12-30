# Starts the bot's game: a copy of the installed game that can send nothing out, with the bot's own mods and saves, in a
# window that doesn't take the keyboard. Refuses when that isn't proven, when the player has a game open, or when less
# than 4 GB of memory would stay free. Waits until its live control answers. With -Show, the window comes to the front
# for a person to play. With -Check, the copy is looked at and nothing started, however little memory is free.
param([switch]$Show, [switch]$Check)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/../../read-env.ps1
. $PSScriptRoot/game-watch.ps1

# Gigabytes: the most the game was seen to take, with a moon loaded and all the bot's mods, and what stays free beside it.
$gameTakes = 5
$staysFree = 4

$install = Get-Setting 'LC_INSTALL'
$bot = Get-Setting 'LC_BOT_GAME'
$port = Get-Setting 'LC_LIVE_PORT'
if (Get-Process 'Lethal Company' -ErrorAction SilentlyContinue)
{
    throw 'Lethal Company is already running; close it first'
}
$players = Get-PlayersGame (Get-SteamFolders)
if ($players)
{
    throw "The player has $players open; the bot's game waits until it is closed"
}
$preloader = Join-Path $bot 'BepInEx/core/BepInEx.Preloader.dll'
if (-not (Test-Path $preloader))
{
    throw "There is no mod loader in $bot; run publish.ps1 first"
}

$copy = & $PSScriptRoot/closed-game.ps1 -Install $install -Bot $bot
Write-Host "Closed: $copy has no way to Steam or Discord, and settings of its own"
if ($Check)
{
    exit 0
}
if ($Show -and (Test-Path (Join-Path $bot 'saves/counted-game.json')))
{
    throw 'A counted game is under way: nobody else plays in it. Take counted-game.json out of the saves folder first'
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
# To whom the mod gives the keyboard back when the game takes it.
$env:LC_WINDOW_IN_FRONT = $Show ? $null : (Get-Front).window
$log = Join-Path $bot 'watch.log'
if (Test-Path $log)
{
    Move-Item $log (Join-Path $bot 'watch-prev.log') -Force
}
$game = Start-Process (Join-Path $copy 'Lethal Company.exe') -ArgumentList $arguments -WorkingDirectory $copy -WindowStyle ($Show ? 'Normal' : 'Minimized') -PassThru
try
{
    $watchArguments = @('-NoProfile', '-File', "`"$PSScriptRoot/watch-bot-game.ps1`"", '-Id', $game.Id, '-Log', "`"$log`"") + @(if ($Show) { '-Show' })
    $watch = Start-Process pwsh -ArgumentList $watchArguments -WindowStyle Hidden -PassThru
    $game.PriorityClass = 'BelowNormal'
    $game.Id | Set-Content (Join-Path $bot 'pid.txt')
    $watching = $false
    foreach ($second in 1..120)
    {
        Start-Sleep -Seconds 1
        if ($game.HasExited)
        {
            throw "The game closed after $second seconds (exit code $($game.ExitCode)); see watch.log, unity.log and BepInEx/LogOutput.log in $bot"
        }
        if ($watch.HasExited)
        {
            throw "The game's watch ended after $second seconds; see $log"
        }
        if (-not $watching)
        {
            $watching = (Test-Path $log) -and (Select-String "watching process $($game.Id)" $log -Quiet)
            if (-not $watching -and $second -ge 30)
            {
                throw "The game isn't watched after $second seconds; see $log"
            }
            continue
        }
        try
        {
            $health = Invoke-RestMethod "http://127.0.0.1:$port/health" -TimeoutSec 2
        }
        catch [System.Net.Http.HttpRequestException], [System.Threading.Tasks.TaskCanceledException], [System.TimeoutException]
        {
            continue
        }
        if (-not $health.nothingOut)
        {
            throw 'The game answered without its web requests closed. Run publish.ps1'
        }
        Write-Host "Running as process $($game.Id), watched by $($watch.Id), after $second seconds: $($health | ConvertTo-Json -Compress)"
        exit 0
    }
    throw "The live control didn't answer within 120 seconds; see $bot/BepInEx/LogOutput.log"
}
catch
{
    if (-not $game.HasExited)
    {
        $game.Kill($true)
        Write-Host 'The game is stopped'
    }
    throw
}
