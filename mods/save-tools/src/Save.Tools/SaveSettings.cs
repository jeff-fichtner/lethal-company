namespace Save.Tools;

/// <summary>This machine's folders, from the environment.</summary>
public sealed class SaveSettings
{
    private static readonly StringComparison Paths = StringComparison.OrdinalIgnoreCase;

    private SaveSettings(IReadOnlyList<string> saves, string copies)
    {
        Saves = saves;
        Copies = copies;
    }

    /// <summary>The folders saves are read from. Nothing is written there.</summary>
    public IReadOnlyList<string> Saves { get; }

    /// <summary>The folder edited copies go to, each in a folder of its own.</summary>
    public string Copies { get; }

    public static SaveSettings Load(Func<string, string?> read)
    {
        var saves = ReadSaves(read);
        var copies = Folder("LC_SAVE_COPIES", Required(read, "LC_SAVE_COPIES"));
        var forbidden = saves.Append(GameFolder());
        foreach (var folder in forbidden)
        {
            if (IsInside(copies, folder) || IsInside(RealPath(copies), RealPath(folder)))
            {
                throw new InvalidOperationException($"LC_SAVE_COPIES is in a folder with saves, where copies never go: {copies} is in {folder}");
            }
        }
        return new SaveSettings(saves, copies);
    }

    /// <summary>The folders in LC_SAVES, which is all that reading needs.</summary>
    public static IReadOnlyList<string> ReadSaves(Func<string, string?> read)
    {
        var folders = Required(read, "LC_SAVES")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(f => Folder("LC_SAVES", f))
            .ToList();
        return folders.Count > 0
            ? folders
            : throw new InvalidOperationException("LC_SAVES names no folder");
    }

    /// <summary>Where the game keeps its saves on every Windows machine.</summary>
    private static string GameFolder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, "AppData", "LocalLow", "ZeekerssRBLX");
    }

    private static string Required(Func<string, string?> read, string name)
    {
        var value = read(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{name} is not set (see .env.example)")
            : value;
    }

    private static string Folder(string name, string value)
    {
        if (!Path.IsPathFullyQualified(value))
        {
            throw new InvalidOperationException($"{name} must be a full path, not {value}");
        }
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        return Directory.Exists(folder)
            ? folder
            : throw new InvalidOperationException($"{name} names a folder that isn't there: {folder}");
    }

    private static bool IsInside(string path, string folder)
    {
        return path.Equals(folder, Paths)
            || path.StartsWith(folder + Path.DirectorySeparatorChar, Paths);
    }

    /// <summary>The path with every link on the way followed.</summary>
    private static string RealPath(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (parent == null)
        {
            return path;
        }
        var here = Path.Combine(RealPath(parent), Path.GetFileName(path));
        var target = Directory.Exists(here)
            ? new DirectoryInfo(here).ResolveLinkTarget(returnFinalTarget: true)
            : null;
        return target == null ? here : RealPath(target.FullName);
    }
}
