using System.Globalization;
using Live.Protocol;

namespace Save.Tools;

/// <summary>Finds saves by name, and puts edited copies in the folder for them.</summary>
public sealed class SaveShelf
{
    private const string General = "LCGeneralSaveData";
    private const string VersionFile = "game-version.txt";

    private readonly SaveSettings _settings;

    public SaveShelf(SaveSettings settings)
    {
        _settings = settings;
    }

    /// <summary>Every save and every copy.</summary>
    public IEnumerable<string> All()
    {
        return _settings.Saves
            .Concat(Directory.EnumerateDirectories(_settings.Copies))
            .SelectMany(SavesIn);
    }

    /// <summary>The save with this full path, or with this file name when only one has it.</summary>
    public string Find(string save)
    {
        var all = All().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var asked = save.Trim().Replace('/', Path.DirectorySeparatorChar);
        var found = all.Where(p => Same(p, asked)).ToList();
        if (found.Count == 0)
        {
            found = all.Where(p => Same(Path.GetFileName(p), asked)).ToList();
        }
        return found.Count switch
        {
            1 => found[0],
            0 => throw new ToolException($"There is no save {save}; list_saves shows them all"),
            _ => throw new ToolException($"{found.Count} saves are named {save}; give the full path of one: {string.Join(", ", found)}"),
        };
    }

    /// <summary>
    /// Writes a copy into a new folder of its own, under the name the game looks for, and reads it back. The game's
    /// version, when known, goes beside it, so that the copy can be edited in its turn.
    /// </summary>
    public SaveFile Write(string name, SaveDocument document, int? gameVersion)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_settings.Copies, NewName())).FullName;
        var path = Path.Combine(folder, name);
        try
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(PackedSave.Pack(PackedSave.NewStart(), document.Write()));
            }
            if (gameVersion != null)
            {
                File.WriteAllText(Path.Combine(folder, VersionFile), gameVersion.Value.ToString(CultureInfo.InvariantCulture));
            }
            var copy = SaveFile.Open(path);
            if (!copy.WritesBackTheSame || copy.Document.Write() != document.Write())
            {
                throw new ToolException("The copy did not read back as it was written; it was taken away again");
            }
            return copy;
        }
        catch
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }
    }

    /// <summary>
    /// The version of the game that last played the saves in this one's folder: from the general file beside a save, or
    /// the note beside a copy. Null when neither tells.
    /// </summary>
    public static int? GameVersion(SaveFile file)
    {
        var folder = Path.GetDirectoryName(file.Path)!;
        var general = Path.Combine(folder, General);
        if (File.Exists(general))
        {
            return SaveFile.Open(general).Document.Int("LastVerPlayed");
        }
        var note = Path.Combine(folder, VersionFile);
        if (!File.Exists(note))
        {
            return null;
        }
        return int.TryParse(File.ReadAllText(note), CultureInfo.InvariantCulture, out var version)
            ? version
            : throw new ToolException($"{note} doesn't hold a version of the game");
    }

    public static IEnumerable<string> SavesIn(string folder)
    {
        return Directory.EnumerateFiles(folder)
            .Where(p => SaveFile.KindOf(Path.GetFileName(p)) != null)
            .Order(StringComparer.Ordinal);
    }

    /// <summary>The time, and a part no other server writing at that moment has.</summary>
    private static string NewName()
    {
        var time = DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        return $"{time}-{Guid.NewGuid():N}";
    }

    private static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
