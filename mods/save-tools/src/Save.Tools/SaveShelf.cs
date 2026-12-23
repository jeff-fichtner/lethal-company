using System.Globalization;
using Live.Protocol;

namespace Save.Tools;

/// <summary>Finds saves by name, and puts edited copies in the folder for them.</summary>
public sealed class SaveShelf
{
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
    /// Writes a copy into a new folder of its own, under the name the game looks for, and reads it back.
    /// </summary>
    public SaveFile Write(string name, SaveDocument document)
    {
        var folder = NewFolder();
        var path = Path.Combine(folder, name);
        try
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(PackedSave.Pack(PackedSave.NewStart(), document.Write()));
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
            File.Delete(path);
            Directory.Delete(folder);
            throw;
        }
    }

    public static IEnumerable<string> SavesIn(string folder)
    {
        return Directory.EnumerateFiles(folder)
            .Where(p => SaveFile.KindOf(Path.GetFileName(p)) != null)
            .Order(StringComparer.Ordinal);
    }

    private string NewFolder()
    {
        var time = DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        for (var number = 1; ; number++)
        {
            var folder = Path.Combine(_settings.Copies, number == 1 ? time : $"{time}-{number}");
            if (!Path.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                return folder;
            }
        }
    }

    private static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
