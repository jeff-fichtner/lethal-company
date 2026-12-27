using Live.Protocol;
using Newtonsoft.Json.Linq;

namespace Live.Tests;

public sealed class CountedGameTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("counted").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void OnceCounted_OnlyFairToolsAnswer()
    {
        var game = Game();
        Assert.Null(game.Refusal("look", fair: true));

        game.Begin(1, notNew: null);

        Assert.Null(game.Refusal("look", fair: true));
        Assert.NotNull(game.Refusal("set_value", fair: false));
    }

    [Fact]
    public void TheCatalog_AsksTheCountedGame()
    {
        var game = Game();
        var catalog = ToolCatalog.From([typeof(Tools)]);
        game.Begin(1, notNew: null);

        Assert.Equal("seen", catalog.Call("look", [], game));
        Assert.Throws<ToolException>(() => catalog.Call("cheat", [], game));
    }

    [Fact]
    public void AfterARestart_TheLockHolds()
    {
        Game().Begin(2, notNew: null);

        var again = Game();

        Assert.True(again.Locked);
        Assert.Equal(2, again.Save);
        Assert.NotNull(again.Refusal("set_value", fair: false));
        Assert.Throws<ToolException>(() => again.Begin(2, notNew: null));
    }

    [Fact]
    public void OnAnotherBuild_NoToolAnswers()
    {
        Game().Begin(1, notNew: null);

        Assert.NotNull(Game("another").Refusal("look", fair: true));
    }

    [Fact]
    public void AfterAnUnfairTool_NothingIsCounted()
    {
        var game = Game();
        game.Refusal("set_value", fair: false);
        game.Refusal("look", fair: true);

        var refused = Assert.Throws<ToolException>(() => game.Begin(1, notNew: null));

        Assert.Contains("set_value", refused.Message);
        Assert.False(game.Locked);
        Assert.False(Game().Locked);
    }

    [Fact]
    public void AGameUnderWay_IsNotCounted()
    {
        Assert.Throws<ToolException>(() => Game().Begin(1, notNew: "2 days are played"));
        Assert.False(Game().Locked);
    }

    [Fact]
    public void EachLoad_IsWrittenDown_AndOtherSavesStayShut()
    {
        Game().Begin(1, notNew: null);
        Game().Saved("a");
        Game().Load(1, "a");
        Game().Load(1, "b");

        Assert.Throws<ToolException>(() => Game().Load(2, "a"));
        var loads = JObject.Parse(File.ReadAllText(Path.Combine(_folder, CountedGame.FileName)))["loads"]!;
        Assert.Equal([true, false], loads.Select(l => (bool)l["asLastSaved"]!));
    }

    [Fact]
    public void ABuild_IsToldByWhatItsFilesHold()
    {
        var one = Path.Combine(_folder, "one.dll");
        var two = Path.Combine(_folder, "two.dll");
        File.WriteAllText(one, "1");
        File.WriteAllText(two, "2");
        var before = CountedGame.BuildOf(one, two);

        Assert.Equal(before, CountedGame.BuildOf(two, one));
        File.WriteAllText(two, "3");
        Assert.NotEqual(before, CountedGame.BuildOf(one, two));
        Assert.NotEqual(before, CountedGame.BuildOf(one));
    }

    private CountedGame Game(string build = "this")
    {
        return new CountedGame(_folder, build);
    }

    public static class Tools
    {
        [LiveTool("look", "Looks", Fair = true)]
        public static object Look()
        {
            return "seen";
        }

        [LiveTool("cheat", "Cheats")]
        public static object Cheat()
        {
            return "done";
        }
    }
}
