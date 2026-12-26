# What start-bot-game.ps1 and watch-bot-game.ps1 both look at, to dot-source.
function Get-FreeGigabytes
{
    return (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
}

# How a running game, or a program it started, reaches outside this machine; nothing when it doesn't. Throws when it
# can't look.
function Get-WayOut([Diagnostics.Process]$game)
{
    $game.Refresh()
    $modules = @($game.Modules)
    if ($game.HasExited)
    {
        return
    }
    if ($modules.Count -eq 0)
    {
        throw 'the libraries it has loaded can''t be read'
    }
    $library = $modules | Where-Object ModuleName -Match '^(steam_api|steamclient|discord_game_sdk)' | Select-Object -First 1
    if ($library)
    {
        return "it loaded $($library.FileName)"
    }
    $ids = @($game.Id) + @((Get-CimInstance Win32_Process -Filter "ParentProcessId=$($game.Id)").ProcessId)
    $home4 = '^((::ffff:)?127\.|::1$)'
    # Asked for every process, as asking for one that has no connection is an error like any other.
    $tcp = Get-NetTCPConnection |
        Where-Object { $_.OwningProcess -in $ids -and $_.State -ne 'Bound' -and ($_.LocalAddress -notmatch $home4 -or ($_.State -ne 'Listen' -and $_.RemoteAddress -notmatch $home4)) } | Select-Object -First 1
    if ($tcp)
    {
        return "a connection from $($tcp.LocalAddress):$($tcp.LocalPort) to $($tcp.RemoteAddress):$($tcp.RemotePort) ($($tcp.State))"
    }
    $udp = Get-NetUDPEndpoint | Where-Object { $_.OwningProcess -in $ids -and $_.LocalAddress -notmatch $home4 } | Select-Object -First 1
    if ($udp)
    {
        return "it is open to the network on UDP $($udp.LocalAddress):$($udp.LocalPort)"
    }
}

# Makes a process, and what it starts from now on, end when this one does, however this one ends: Windows closes what is
# in the job with the job's last handle, which only this process holds.
function Join-Life([Diagnostics.Process]$game)
{
    Add-Type -Namespace Watch -Name Job -MemberDefinition @'
        [DllImport("kernel32", SetLastError = true)] public static extern IntPtr CreateJobObjectW(IntPtr security, IntPtr name);
        [DllImport("kernel32", SetLastError = true)] public static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] limits, int size);
        [DllImport("kernel32", SetLastError = true)] public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
'@
    # JOBOBJECT_EXTENDED_LIMIT_INFORMATION (kind 9) of a 64-bit process, with JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE as its flags.
    $limits = [byte[]]::new(144)
    [BitConverter]::GetBytes(0x2000).CopyTo($limits, 16)
    $job = [Watch.Job]::CreateJobObjectW([IntPtr]::Zero, [IntPtr]::Zero)
    if ($job -eq [IntPtr]::Zero -or -not [Watch.Job]::SetInformationJobObject($job, 9, $limits, $limits.Length) -or -not [Watch.Job]::AssignProcessToJobObject($job, $game.Handle))
    {
        throw "the game can't be tied to its watch (Windows error $([Runtime.InteropServices.Marshal]::GetLastWin32Error()))"
    }
}
