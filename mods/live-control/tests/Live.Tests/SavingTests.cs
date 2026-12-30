using Live.Tools.Thinking;

namespace Live.Tests;

public class SavingTests
{
    [Fact]
    public void InOrbitAsHost_TheRunIsSaved()
    {
        Assert.Null(Saving.Refusal(hosts: true, challenge: false, inOrbit: true, loadingMoon: false));
    }

    [Theory]
    [InlineData(false, false, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, true, true)]
    public void WhereTheGameWritesNothingOfTheRun_TheReasonIsGiven(bool hosts, bool challenge, bool inOrbit, bool loadingMoon)
    {
        Assert.NotNull(Saving.Refusal(hosts, challenge, inOrbit, loadingMoon));
    }

    [Theory]
    [InlineData("Error while trying to save game values when disconnecting as host: System.NullReferenceException", true)]
    [InlineData("An error occured while getting item data to save for item type: Shotgun; gameobject 'Shotgun(Clone)'", true)]
    [InlineData("SAVE ITEMS IN SHIP CALLED! inShipPhase: True", false)]
    [InlineData("Got no ship grabbable items to save.", false)]
    public void TheGamesOwnWordsForAFailedSave_AreKnown(string line, bool failed)
    {
        Assert.Equal(failed, Saving.IsFailure(line));
    }

    [Theory]
    [InlineData("1", "Digit1")]
    [InlineData("0", "Digit0")]
    [InlineData("LeftCtrl", "LeftCtrl")]
    [InlineData("12", null)]
    [InlineData("-3", null)]
    [InlineData("", null)]
    public void AKeysName_IsNeverTakenForItsPlaceInTheList(string asked, string? name)
    {
        Assert.Equal(name, KeyNames.Of(asked));
    }
}
