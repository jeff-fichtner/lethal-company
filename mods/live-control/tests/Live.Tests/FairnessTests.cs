using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Live.Tests;

/// <summary>The fair player's hands and its day meet the game's things only through its eyes.</summary>
public class FairnessTests
{
    [Theory]
    [InlineData("Player.cs")]
    [InlineData("Errands.cs")]
    [InlineData("Hands.cs")]
    public void ThePlayer_ReadsNothingThatKnowsTheWholeBuilding(string file)
    {
        var code = Read(file);

        var known = Regex.Matches(code, @"\b(RoundManager|SpawnedEnemies|FindObject\w*|Here\.(Enemies|Scrap)|StateTools\.(Surroundings|Hazards)|Moves\.Doors|WalkableMap|Rooms|NavMesh|Physics|Threats)\b");

        Assert.Empty(known.Select(m => m.Value));
    }

    private static string Read(string file, [CallerFilePath] string here = "")
    {
        return File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "Live.Tools", "Fair", file));
    }
}
