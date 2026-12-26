# What start-bot-game.ps1 and watch-bot-game.ps1 both look at, to dot-source.
function Get-FreeGigabytes
{
    return (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
}

# How a running game reaches outside this machine, or nothing when it doesn't.
function Get-WayOut([Diagnostics.Process]$game)
{
    $game.Refresh()
    $library = $game.Modules | Where-Object ModuleName -Match '^(steam_api|steamclient|discord_game_sdk)' | Select-Object -First 1
    if ($library)
    {
        return "it loaded $($library.FileName)"
    }
    $home4 = '^(127\.|::1$)'
    $tcp = Get-NetTCPConnection -OwningProcess $game.Id -ErrorAction SilentlyContinue |
        Where-Object { $_.State -ne 'Bound' -and ($_.LocalAddress -notmatch $home4 -or ($_.State -ne 'Listen' -and $_.RemoteAddress -notmatch $home4)) } | Select-Object -First 1
    if ($tcp)
    {
        return "a connection from $($tcp.LocalAddress):$($tcp.LocalPort) to $($tcp.RemoteAddress):$($tcp.RemotePort) ($($tcp.State))"
    }
    $udp = Get-NetUDPEndpoint -OwningProcess $game.Id -ErrorAction SilentlyContinue | Where-Object LocalAddress -NotMatch $home4 | Select-Object -First 1
    if ($udp)
    {
        return "it is open to the network on UDP $($udp.LocalAddress):$($udp.LocalPort)"
    }
}
