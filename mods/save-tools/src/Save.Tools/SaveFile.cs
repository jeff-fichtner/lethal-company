using Live.Protocol;

namespace Save.Tools;

public enum SaveKind
{
    /// <summary>A ship's save, one of the game's three slots.</summary>
    Ship,

    /// <summary>Settings, level and the slot in use, shared by all ships.</summary>
    General,

    /// <summary>The result of the weekly challenge moon.</summary>
    Challenge,
}

/// <summary>A save read from disk. The file is only read.</summary>
public sealed class SaveFile
{
    private readonly string _text;

    private SaveFile(string path, byte[] start, string text)
    {
        Path = path;
        Start = start;
        _text = text;
        Document = SaveDocument.Parse(text, Name);
    }

    public string Path { get; }

    public string Name => System.IO.Path.GetFileName(Path);

    public SaveKind Kind => KindOf(Name) ?? throw new ToolException($"{Name} is not a name the game gives a save");

    /// <summary>The random bytes the file starts with.</summary>
    public byte[] Start { get; }

    public SaveDocument Document { get; }

    /// <summary>Whether writing the values back unchanged gives the very text that was read.</summary>
    public bool WritesBackTheSame => Document.Write() == _text;

    public static SaveKind? KindOf(string name)
    {
        return name switch
        {
            "LCSaveFile1" or "LCSaveFile2" or "LCSaveFile3" => SaveKind.Ship,
            "LCGeneralSaveData" => SaveKind.General,
            "LCChallengeFile" => SaveKind.Challenge,
            _ => null,
        };
    }

    public static SaveFile Open(string path)
    {
        var name = System.IO.Path.GetFileName(path);
        byte[] bytes;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (IOException e)
        {
            throw new ToolException($"{name} can't be read: {e.Message}");
        }
        var (start, text) = PackedSave.Unpack(bytes, name);
        return new SaveFile(path, start, text);
    }
}
