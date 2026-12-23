# Starts the bot's game: the installed game with the bot's own mods and saves, in a window that doesn't take the
# keyboard. Waits until its live control answers. With -Show, the window comes to the front for a person to play.
param([switch]$Show)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/../../read-env.ps1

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

$arguments = @(
    '--doorstop-enable', 'true',
    '--doorstop-target', "`"$($preloader.Replace('/', '\'))`"",
    '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720',
    '-logFile', "`"$(Join-Path $bot 'unity.log')`"")
# The folder the live control writes recorded ways to.
$env:LC_TRAILS = Join-Path $PSScriptRoot 'trails'
$game = Start-Process (Join-Path $install 'Lethal Company.exe') -ArgumentList $arguments -WorkingDirectory $install -WindowStyle ($Show ? 'Normal' : 'Minimized') -PassThru
$game.Id | Set-Content (Join-Path $bot 'pid.txt')

foreach ($second in 1..120)
{
    Start-Sleep -Seconds 1
    if ($game.HasExited)
    {
        throw "The game closed by itself after $second seconds (exit code $($game.ExitCode)); see $bot\unity.log"
    }
    try
    {
        $health = Invoke-RestMethod "http://127.0.0.1:$port/health" -TimeoutSec 2
        Write-Host "Running as process $($game.Id) after $second seconds: $($health | ConvertTo-Json -Compress)"
        exit 0
    }
    catch [System.Net.Http.HttpRequestException], [System.Threading.Tasks.TaskCanceledException], [System.TimeoutException]
    {
        continue
    }
}
throw "The live control didn't answer within 120 seconds; see $bot\BepInEx\LogOutput.log"
