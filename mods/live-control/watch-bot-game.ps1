# Runs beside the bot's game until it ends, and closes it when it reaches outside this machine or memory gets short.
param([Parameter(Mandatory)][int]$Id, [Parameter(Mandatory)][string]$Log)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/game-watch.ps1

$lowest = [double]::MaxValue
$most = 0
while ($game = Get-Process -Id $Id -ErrorAction SilentlyContinue)
{
    $free = Get-FreeGigabytes
    $lowest = [Math]::Min($lowest, $free)
    $most = [Math]::Max($most, $game.PrivateMemorySize64 / 1GB)
    $why = if ($free -lt 3) { 'only {0:0.0} GB of memory is free' -f $free } else { Get-WayOut $game }
    if ($why)
    {
        Stop-Process -Id $Id -Force
        "$(Get-Date -Format s) closed the game: $why" | Add-Content $Log
        break
    }
    Start-Sleep -Seconds 2
}
'{0} the game is closed. Least memory free {1:0.0} GB, most used by the game {2:0.0} GB' -f (Get-Date -Format s), $lowest, $most | Add-Content $Log
