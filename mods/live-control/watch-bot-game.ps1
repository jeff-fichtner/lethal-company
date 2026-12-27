# Runs beside the bot's game until it ends, and closes it when the player starts a game, when it reaches outside this
# machine, when memory gets short, or when it can't be watched. Without -Show it keeps the game's window behind all
# others, and closes the game when it has the keyboard at two looks in a row: the mod gives it back at once. The game
# ends with this script, however that ends.
param([Parameter(Mandatory)][int]$Id, [Parameter(Mandatory)][string]$Log, [double]$LeastFree = 3, [switch]$Show)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/game-watch.ps1

function Write-Log([string]$text)
{
    "$(Get-Date -Format s) $text" | Add-Content $Log
}

$lowest = [double]::MaxValue
$most = 0
$watching = $false
$blind = 0
$behind = $false
$inFront = 0
$why = $null
$game = $null
try
{
    $game = Get-Process -Id $Id
    Join-Life $game
    $steamFolders = Get-SteamFolders
    while (-not $game.HasExited)
    {
        try
        {
            $free = Get-FreeGigabytes
            $lowest = [Math]::Min($lowest, $free)
            $players = Get-PlayersGame $steamFolders
            $why = if ($players) { "the player has $players open" }
                elseif ($free -lt $LeastFree) { 'only {0:0.0} GB of memory is free' -f $free }
                else { Get-WayOut $game }
            $inFront = if (-not $Show -and (Get-Front).process -eq $Id) { $inFront + 1 } else { 0 }
            if (-not $why -and $inFront -eq 2)
            {
                $why = 'it took the keyboard and kept it'
            }
            if (-not $Show -and (Move-Behind $game) -and -not $behind)
            {
                Write-Log 'the window is kept behind the others'
                $behind = $true
            }
            $most = [Math]::Max($most, $game.PrivateMemorySize64 / 1GB)
            $blind = 0
        }
        catch
        {
            # Once can happen while the game starts or ends.
            $blind++
            if ($blind -eq 2)
            {
                $why = "it can't be watched: $($_.Exception.Message)"
            }
        }
        if ($why)
        {
            break
        }
        if (-not $watching -and $blind -eq 0)
        {
            # start-bot-game.ps1 waits for this line.
            Write-Log "watching process $Id"
            $watching = $true
        }
        Start-Sleep -Seconds 2
    }
}
catch
{
    $why = "its watch failed: $($_.Exception.Message)"
}
finally
{
    if ($why -and $game -and -not $game.HasExited)
    {
        $game.Kill($true)
        Write-Log "closed the game: $why"
    }
    Write-Log ('the game is closed. Least memory free {0:0.0} GB, most used by the game {1:0.0} GB' -f $lowest, $most)
}
