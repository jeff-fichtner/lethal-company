# Tries watch-bot-game.ps1 against small programs that stand in for the game: each does one thing the watch has to close
# it for, or nothing wrong. Takes about 40 seconds and only stops what it started. Needs node, and no game.
$ErrorActionPreference = 'Stop'
$watchScript = Join-Path $PSScriptRoot '../../watch-bot-game.ps1' | Resolve-Path
$node = (Get-Command node).Source
$folder = Join-Path ([IO.Path]::GetTempPath()) "watch-trial-$PID"
New-Item -ItemType Directory $folder | Out-Null

# A harmless library of Windows under Steam's name, and a program that loads it.
Copy-Item (Join-Path ([Environment]::SystemDirectory) 'version.dll') (Join-Path $folder 'steam_api64.dll')
@'
Add-Type -Namespace Trial -Name Library -MemberDefinition '[DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibraryW(string file);'
Start-Sleep 5
[Trial.Library]::LoadLibraryW((Join-Path $PSScriptRoot 'steam_api64.dll')) | Out-Null
Start-Sleep 20
'@ | Set-Content (Join-Path $folder 'load.ps1')

# A small window of 25 seconds, and one that answers nobody after 3.
@'
Add-Type -AssemblyName System.Windows.Forms
$form = [Windows.Forms.Form]@{ Text = 'Stands in for the game'; Width = 300; Height = 120 }
$timer = [Windows.Forms.Timer]@{ Interval = 23000 }
$timer.Add_Tick({ $form.Close() })
$timer.Start()
[Windows.Forms.Application]::Run($form)
'@ | Set-Content (Join-Path $folder 'window.ps1')
(Get-Content (Join-Path $folder 'window.ps1') -Raw).Replace('23000', '3000').Replace('$form.Close()', '$until = (Get-Date).AddSeconds(20); while ((Get-Date) -lt $until) { }; $form.Close()') |
    Set-Content (Join-Path $folder 'hung.ps1')

$closed = 'closed the game: '
$cases = @(
    @{ name = 'quiet'; closes = $false; says = 'the game is closed' }
    @{ name = 'listen'; closes = $true; says = $closed + 'node has a connection from .*Listen' }
    @{ name = 'connect'; closes = $true; says = $closed + 'node has a connection from .*Established' }
    @{ name = 'udp'; closes = $true; says = $closed + 'node is open to the network on UDP' }
    @{ name = 'child'; closes = $true; says = $closed + 'node is open to the network on UDP' }
    @{ name = 'library'; closes = $true; says = $closed + 'it loaded .*steam_api64' }
    @{ name = 'memory'; closes = $true; says = $closed + 'only .* GB of memory is free' }
    @{ name = 'player'; closes = $true; says = $closed + 'the player has Trial open' }
    @{ name = 'blind'; closes = $true; says = $closed + 'it can''t be watched: no answer' }
    @{ name = 'watch killed'; closes = $true; says = 'watching process' }
    @{ name = 'window'; closes = $false; says = 'the window is kept behind the others' }
    @{ name = 'hung'; closes = $true; says = $closed + 'the player has Trial open' }
)
# The real watch beside one changed look: a player's game is open, or opens after 9 seconds, or a look that always fails.
$changed = @{ hung = "function Get-PlayersGame { if (((Get-Date) - `$game.StartTime).TotalSeconds -gt 9) { 'Trial' } }"; player = "function Get-PlayersGame { 'Trial' }"; blind = "function Get-WayOut { throw 'no answer' }" }
$looks = Get-Content (Join-Path $PSScriptRoot '../../game-watch.ps1') -Raw
foreach ($name in $changed.Keys)
{
    New-Item -ItemType Directory (Join-Path $folder $name) | Out-Null
    Copy-Item $watchScript (Join-Path $folder $name)
    "$looks`n$($changed[$name])" | Set-Content (Join-Path $folder "$name/game-watch.ps1")
}

try
{
    foreach ($case in $cases)
    {
        $case.log = Join-Path $folder "$($case.name).log"
        $does = if ($case.name -in 'memory', 'player', 'blind', 'watch killed') { 'quiet' } else { $case.name }
        $case.game = if ($does -eq 'library')
        {
            Start-Process pwsh -ArgumentList '-NoProfile', '-File', "`"$(Join-Path $folder 'load.ps1')`"" -WindowStyle Hidden -PassThru
        }
        elseif ($does -in 'window', 'hung')
        {
            Start-Process pwsh -ArgumentList '-NoProfile', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $folder "$does.ps1")`"" -PassThru
        }
        else
        {
            Start-Process $node -ArgumentList "`"$(Join-Path $PSScriptRoot 'stand-in.mjs')`"", $does -WindowStyle Hidden -PassThru
        }
        $script = if ($changed.ContainsKey($case.name)) { Join-Path $folder "$($case.name)/watch-bot-game.ps1" } else { $watchScript }
        # The trial is about ways out, on a machine as full as it happens to be.
        $least = if ($case.name -eq 'memory') { 100000 } else { 0 }
        $case.watch = Start-Process pwsh -ArgumentList '-NoProfile', '-File', "`"$script`"", '-Id', $case.game.Id, '-Log', "`"$($case.log)`"", '-LeastFree', $least -WindowStyle Hidden -PassThru
    }
    $killed = $cases | Where-Object name -eq 'watch killed'
    foreach ($tenth in 1..150)
    {
        if ((Test-Path $killed.log) -and (Select-String 'watching process' $killed.log -Quiet))
        {
            break
        }
        Start-Sleep -Milliseconds 100
    }
    $killed.watch.Kill()

    $wrong = 0
    foreach ($case in $cases)
    {
        $case.watch.WaitForExit(40000) | Out-Null
        $ended = $case.game.WaitForExit(2000)
        # Left alone, each lives for 25 seconds.
        $lived = if ($ended) { ($case.game.ExitTime - $case.game.StartTime).TotalSeconds } else { [double]::PositiveInfinity }
        $right = $ended -and $case.watch.HasExited -and (($lived -lt 20) -eq $case.closes) -and
            (Test-Path $case.log) -and (Select-String $case.says $case.log -Quiet)
        $wrong += $right ? 0 : 1
        Write-Host ('{0} {1}, {2:0} s' -f ($right ? 'ok   ' : 'WRONG'), $case.name, $lived)
        if (-not $right)
        {
            Write-Host "      lived $lived s: $((Get-Content $case.log -ErrorAction SilentlyContinue) -join ' / ')"
        }
    }
}
finally
{
    foreach ($case in $cases)
    {
        foreach ($process in $case.watch, $case.game | Where-Object { $_ -and -not $_.HasExited })
        {
            $process.Kill($true)
        }
    }
    Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
}
if ($wrong -gt 0)
{
    throw "$wrong of $($cases.Count) cases went wrong"
}
Write-Host "All $($cases.Count) cases are right"
