# What start-bot-game.ps1 and watch-bot-game.ps1 both look at, to dot-source.
function Get-FreeGigabytes
{
    return (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
}

# The folders Steam installs games in, on every drive, also one that isn't plugged in.
function Get-SteamFolders
{
    $steam = (Get-ItemProperty 'HKCU:/Software/Valve/Steam').SteamPath
    $list = Get-Content (Join-Path $steam 'steamapps/libraryfolders.vdf') -Raw
    $folders = @([regex]::Matches($list, '"path"\s+"([^"]+)"') | ForEach-Object { [IO.Path]::GetFullPath([IO.Path]::Combine($_.Groups[1].Value.Replace('\\', '\'), 'steamapps/common')) + '\' })
    if ($folders.Count -eq 0)
    {
        throw "Steam's list of folders in $steam can't be read, so nobody can tell whether the player has a game open"
    }
    return $folders
}

# The file a program runs from, also where only its name may be asked, as with one started as administrator.
function Get-ProgramFile([Diagnostics.Process]$process)
{
    if ($process.Path)
    {
        return $process.Path
    }
    if (-not ('Watch.Program' -as [type]))
    {
        Add-Type -Namespace Watch -Name Program -MemberDefinition @'
        [DllImport("kernel32")] public static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, char[] name, ref uint size);
'@
    }
    # 0x1000: to ask for its name only.
    $handle = [Watch.Program]::OpenProcess(0x1000, $false, $process.Id)
    if ($handle -eq [IntPtr]::Zero)
    {
        return
    }
    $name = [char[]]::new(1024)
    $size = [uint32]$name.Length
    $found = [Watch.Program]::QueryFullProcessImageNameW($handle, 0, $name, [ref]$size)
    [Watch.Program]::CloseHandle($handle) | Out-Null
    if ($found)
    {
        return [string]::new($name, 0, $size)
    }
}

# The game the player has open, or nothing: any program with a window that runs from one of the folders, or that doesn't
# tell where it runs from.
function Get-PlayersGame([string[]]$folders)
{
    foreach ($process in Get-Process | Where-Object MainWindowHandle -NE 0)
    {
        $path = Get-ProgramFile $process
        if (-not $path -and -not $process.HasExited)
        {
            return "$($process.ProcessName) (which may be a game: Windows doesn't tell its file)"
        }
        if ($path -and ($folders | Where-Object { $path.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }))
        {
            return $process.ProcessName
        }
    }
}

# The window that has the keyboard, and the process it belongs to.
function Get-Front
{
    if (-not ('Watch.Front' -as [type]))
    {
        Add-Type -Namespace Watch -Name Front -MemberDefinition @'
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
'@
    }
    $window = [Watch.Front]::GetForegroundWindow()
    $process = [uint32]0
    [Watch.Front]::GetWindowThreadProcessId($window, [ref]$process) | Out-Null
    return @{ window = $window; process = $process }
}

# Puts a game's window behind all others, without closing, hiding or activating it. Whether it has one yet.
function Move-Behind([Diagnostics.Process]$game)
{
    if (-not ('Watch.Window' -as [type]))
    {
        Add-Type -Namespace Watch -Name Window -MemberDefinition '[DllImport("user32", SetLastError = true)] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);'
    }
    $game.Refresh()
    if ($game.MainWindowHandle -eq [IntPtr]::Zero)
    {
        return $false
    }
    # 1: below all others. 0x4013: its size, its place and the keyboard stay as they are, and nobody waits for a game that
    # hangs or loads.
    if (-not [Watch.Window]::SetWindowPos($game.MainWindowHandle, [IntPtr]1, 0, 0, 0, 0, 0x4013))
    {
        throw "the game's window can't be put behind the others (Windows error $([Runtime.InteropServices.Marshal]::GetLastWin32Error()))"
    }
    return $true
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
    $library = $modules | Where-Object ModuleName -Match '^(steam_api|steamclient|discord_game_sdk|_?nvngx)' | Select-Object -First 1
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
        return "$((Get-Process -Id $tcp.OwningProcess -ErrorAction SilentlyContinue).ProcessName) has a connection from $($tcp.LocalAddress):$($tcp.LocalPort) to $($tcp.RemoteAddress):$($tcp.RemotePort) ($($tcp.State))"
    }
    $udp = Get-NetUDPEndpoint | Where-Object { $_.OwningProcess -in $ids -and $_.LocalAddress -notmatch $home4 } | Select-Object -First 1
    if ($udp)
    {
        return "$((Get-Process -Id $udp.OwningProcess -ErrorAction SilentlyContinue).ProcessName) is open to the network on UDP $($udp.LocalAddress):$($udp.LocalPort)"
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
