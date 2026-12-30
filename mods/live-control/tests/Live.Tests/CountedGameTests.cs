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
        var game = NewGame();
        Assert.Null(game.Refusal("look", fair: true));

        game.Begin(1, "run", notNew: null);

        Assert.Null(game.Refusal("look", fair: true));
        Assert.NotNull(game.Refusal("set_value", fair: false));
    }

    [Fact]
    public void TheCatalog_AsksTheCountedGame()
    {
        var game = NewGame();
        var catalog = ToolCatalog.From([typeof(Tools)]);
        game.Begin(1, "run", notNew: null);

        Assert.Equal("seen", catalog.Call("look", [], game));
        Assert.Throws<ToolException>(() => catalog.Call("cheat", [], game));
    }

    [Fact]
    public void AfterARestart_TheLockHolds()
    {
        NewGame(2).Begin(2, "run", notNew: null);

        var again = Game();

        Assert.True(again.Locked);
        Assert.Equal(2, again.Save);
        Assert.NotNull(again.Refusal("set_value", fair: false));
        Assert.Throws<ToolException>(() => again.Begin(2, "run", notNew: null));
    }

    [Fact]
    public void OnAnotherBuild_NoToolAnswers()
    {
        NewGame().Begin(1, "run", notNew: null);

        Assert.NotNull(Game("another").Refusal("look", fair: true));
    }

    [Fact]
    public void AfterAnUnfairTool_NothingIsCounted()
    {
        var game = NewGame();
        game.Refusal("set_value", fair: false);
        game.Refusal("look", fair: true);

        var refused = Assert.Throws<ToolException>(() => game.Begin(1, "run", notNew: null));

        Assert.Contains("set_value", refused.Message);
        Assert.False(game.Locked);
        Assert.False(Game().Locked);
    }

    [Fact]
    public void AGameUnderWay_IsNotCounted()
    {
        Assert.Throws<ToolException>(() => NewGame().Begin(1, "run", notNew: "2 days are played"));
        Assert.False(Game().Locked);
    }

    [Fact]
    public void EachLoad_IsWrittenDown_AndOtherSavesStayShut()
    {
        NewGame().Begin(1, "run", notNew: null);
        Game().Saved("a");
        Game().Loaded("a");
        Game().Loaded("b");

        Assert.Throws<ToolException>(() => Game().Open(2, isThere: true));
        var loads = JObject.Parse(File.ReadAllText(Path.Combine(_folder, CountedGame.FileName)))["loads"]!;
        Assert.Equal([true, false], loads.Select(l => (bool)l["asLastSaved"]!));
    }

    [Fact]
    public void ASaveThatWasThere_IsNotCounted()
    {
        var game = Game();
        game.Open(1, isThere: true);

        Assert.Throws<ToolException>(() => game.Begin(1, "run", notNew: null));
    }

    [Fact]
    public void ABuildWithChangesThatNoCommitHas_IsNotCounted()
    {
        Assert.Throws<ToolException>(() => NewGame(commit: "abc-changed").Begin(1, "run", notNew: null));
    }

    [Fact]
    public void OnceTheCrewIsFired_NothingPlaysOn()
    {
        NewGame().Begin(1, "run", notNew: null);
        Game().Fired();

        Assert.NotNull(Game().Refusal("fair_day", fair: true));
        Assert.Null(Game().Refusal("fair_run", fair: true));
    }

    [Fact]
    public void WhatIsDone_IsWrittenDown_AndWhatOnlyShowsIsNot()
    {
        var game = NewGame();
        game.Note("fair_day", "{}");
        game.Begin(1, "run", notNew: null);
        game.Note("fair_run", "{}");
        game.Note("fair_ship", """{"act":"land"}""");

        var calls = File.ReadAllLines(Path.Combine(_folder, CountedGame.CallsName));
        Assert.EndsWith("""fair_ship {"act":"land"}""", Assert.Single(calls));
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

    private CountedGame NewGame(int save = 1, string commit = "abc")
    {
        var game = Game(commit: commit);
        game.Open(save, isThere: false);
        return game;
    }

    private CountedGame Game(string build = "this", string commit = "abc")
    {
        return new CountedGame(_folder, build, commit, ["plugins/one.dll"]);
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
