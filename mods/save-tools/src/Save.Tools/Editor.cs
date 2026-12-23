using Live.Protocol;

namespace Save.Tools;

public sealed record EditAnswer(string Copy, IReadOnlyList<string> Done, IReadOnlyList<SaveChange> Changed, int Unchanged, string? Note);

/// <summary>Makes an edit, checks that it touched nothing else, and writes the copy.</summary>
public static class Editor
{
    private const string General = "LCGeneralSaveData";

    public static EditAnswer Edit(SaveShelf shelf, SaveFile file, ShipEdit edit)
    {
        if (file.Kind == SaveKind.General)
        {
            throw new ToolException($"{file.Name} is read only here: it holds the settings, the player's level and the slot in use");
        }
        if (file.Kind == SaveKind.Challenge)
        {
            throw new ToolException($"{file.Name} is read only here: it is the score of the week's challenge, whose ship the game sets up itself");
        }
        if (!file.WritesBackTheSame)
        {
            throw new ToolException($"{file.Name} doesn't come out the same when it is written back unchanged, so a copy could lose something");
        }
        var note = edit.UsesLists ? CheckVersion(file) : null;
        var (edited, done) = edit.Apply(file.Document);
        var changed = SaveChange.Between(file.Document, edited);
        if (changed.Count == 0)
        {
            throw new ToolException("That changes nothing: the save already is that way");
        }
        var stray = changed
            .Select(c => c.Key)
            .Except(edit.MayChange())
            .ToList();
        if (stray.Count > 0)
        {
            throw new InvalidOperationException($"The edit reached keys it has no business with: {string.Join(", ", stray)}");
        }
        var copy = shelf.Write(file.Name, edited);
        var written = SaveChange.Between(file.Document, copy.Document);
        var unchanged = file.Document.Keys.Count(k => file.Document.Entry(k) == copy.Document.Entry(k));
        return new EditAnswer(copy.Path, done, written, unchanged, note);
    }

    /// <summary>
    /// Saves name items, furniture and moons by their number in the game's lists, so the lists here have to be
    /// those of the game that plays the save. The general file beside the save says which version that is.
    /// </summary>
    private static string? CheckVersion(SaveFile file)
    {
        var general = Path.Combine(Path.GetDirectoryName(file.Path)!, General);
        var version = File.Exists(general) ? SaveFile.Open(general).Document.Int("LastVerPlayed") : null;
        if (version == null)
        {
            return $"No file beside this save tells the game's version. Items, furniture and moons are numbered as in version {GameLists.Version}";
        }
        return version == GameLists.Version
            ? null
            : throw new ToolException($"This save was last played with version {version} of the game, and the lists of items, furniture and moons here are from version {GameLists.Version}");
    }
}
