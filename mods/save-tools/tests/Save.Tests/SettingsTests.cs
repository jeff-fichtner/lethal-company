using Save.Tools;

namespace Save.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly MadeUp _made = new();

    public void Dispose()
    {
        _made.Dispose();
    }

    [Theory]
    [InlineData("LC_SAVES")]
    [InlineData("LC_SAVE_COPIES")]
    public void AMissingSetting_IsNamed(string missing)
    {
        var refusal = Assert.Throws<InvalidOperationException>(() => SaveSettings.Load(name => name == missing ? " " : _made.Saves));
        Assert.Contains(missing, refusal.Message);
    }

    [Fact]
    public void NoFolderAtAll_IsRefused()
    {
        Assert.Contains("names no folder", Assert.Throws<InvalidOperationException>(() => MadeUp.Settings(" ; ", _made.Copies)).Message);
    }

    [Fact]
    public void AFolderThatIsNotThere_IsNamed()
    {
        var gone = Path.Combine(_made.Saves, "gone");
        Assert.Contains(gone, Assert.Throws<InvalidOperationException>(() => MadeUp.Settings(gone, _made.Copies)).Message);
        Assert.Throws<InvalidOperationException>(() => MadeUp.Settings("saves", _made.Copies));
    }

    [Fact]
    public void Copies_NeverGoIntoAFolderWithSaves()
    {
        var inside = Directory.CreateDirectory(Path.Combine(_made.Saves, "copies")).FullName;
        Assert.Throws<InvalidOperationException>(() => MadeUp.Settings(_made.Saves, _made.Saves));
        Assert.Throws<InvalidOperationException>(() => MadeUp.Settings(_made.Saves, inside));
        Assert.Throws<InvalidOperationException>(() => MadeUp.Settings($"{_made.Copies};{_made.Saves}", inside.ToUpperInvariant()));
    }

    [Fact]
    public void ASaveNamedOnlyByItsFile_HasToBeTheOnlyOne()
    {
        var file = _made.Put();
        Assert.Equal(file.Path, _made.Shelf.Find("lcsavefile1"));
        var copy = _made.Shelf.Write(file.Name, file.Document, null);
        Assert.Contains(copy.Path, Assert.Throws<Live.Protocol.ToolException>(() => _made.Shelf.Find("LCSaveFile1")).Message);
        Assert.Equal(file.Path, _made.Shelf.Find(file.Path.Replace('\\', '/')));
        Assert.Throws<Live.Protocol.ToolException>(() => _made.Shelf.Find("LCSaveFile2"));
    }
}
