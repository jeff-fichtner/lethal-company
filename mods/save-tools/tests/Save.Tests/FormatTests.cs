using Live.Protocol;
using Save.Tools;

namespace Save.Tests;

public class FormatTests
{
    /// <summary>Packed by another implementation of the same format.</summary>
    private const string Packed = "AAECAwQFBgcICQoLDA0OD67YZsSroaqhQMDTexB8H59cmL45Hshcs1GvaNK6EjcwktUjccfdhNT5KPokTLlFhA==";

    private const string Text = """{"FileGameVers":{"__type":"int","value":81}}""";

    [Fact]
    public void Unpack_GivesTheTextAndTheStart()
    {
        var (start, text) = PackedSave.Unpack(Convert.FromBase64String(Packed), "a save");
        Assert.Equal(Text, text);
        Assert.Equal(Enumerable.Range(0, 16).Select(i => (byte)i), start);
    }

    [Fact]
    public void Pack_WithTheSameStart_GivesTheSameFile()
    {
        var (start, text) = PackedSave.Unpack(Convert.FromBase64String(Packed), "a save");
        Assert.Equal(Packed, Convert.ToBase64String(PackedSave.Pack(start, text)));
    }

    [Fact]
    public void Write_Unchanged_GivesTheSameText()
    {
        Assert.Equal(MadeUp.Ship, SaveDocument.Parse(MadeUp.Ship, "made up").Write());
    }

    [Fact]
    public void TextWithSlashesAndCurlyQuotes_IsReadAsTheGameMeansIt()
    {
        var save = SaveDocument.Parse(MadeUp.Ship, "made up");
        Assert.Equal("""{"é":"a\nb/c “d” \/"}""", (string?)save.Value("SomeMod"));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(64)]
    public void Unpack_AFileThatIsNoSave_SaysSo(int length)
    {
        Assert.Throws<ToolException>(() => PackedSave.Unpack(new byte[length], "LCSaveFile1"));
    }

    [Theory]
    [InlineData("""{"a":{"__type":"int","value":1},"a":{"__type":"int","value":2}}""")]
    [InlineData("""{"a":5}""")]
    [InlineData("""{"a":""")]
    public void Parse_AFormItDoesNotKnow_SaysSo(string text)
    {
        Assert.Throws<ToolException>(() => SaveDocument.Parse(text, "LCSaveFile1"));
    }

    [Fact]
    public void Edit_ASaveThatWouldNotWriteBackTheSame_IsRefused()
    {
        using var made = new MadeUp();
        var file = made.Put("""{ "GroupCredits":{"__type":"int","value":1}}""");
        var refusal = Assert.Throws<ToolException>(() => made.Edit(new ShipEdit { Credits = 5 }, file));
        Assert.Contains("written back unchanged", refusal.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(made.Copies));
    }

    [Fact]
    public void Write_EachCopyGetsAFolderOfItsOwn_AndPacksAnew()
    {
        using var made = new MadeUp();
        var file = made.Put();
        var one = made.Shelf.Write(file.Name, file.Document, null);
        var two = made.Shelf.Write(file.Name, file.Document, null);
        Assert.NotEqual(one.Path, two.Path);
        Assert.NotEqual(one.Start, two.Start);
        Assert.Equal(one.Document.Write(), two.Document.Write());
        Assert.Equal("LCSaveFile1", one.Name);
    }
}
