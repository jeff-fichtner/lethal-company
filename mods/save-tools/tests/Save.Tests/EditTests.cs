using Live.Protocol;
using Save.Tools;

namespace Save.Tests;

public sealed class EditTests : IDisposable
{
    private readonly MadeUp _made = new();

    public void Dispose()
    {
        _made.Dispose();
    }

    [Fact]
    public void Numbers_AreSet_AndEveryOtherKeyStays()
    {
        var file = _made.Put();
        var before = File.ReadAllBytes(file.Path);
        var (answer, copy) = _made.Edit(new ShipEdit { Credits = 5000, Quota = 500, Filled = 120, Days = 3, Moon = "titan", Seed = 1234 }, file);
        Assert.Equal(5000, copy.Int("GroupCredits"));
        Assert.Equal(500, copy.Int("ProfitQuota"));
        Assert.Equal(120, copy.Int("QuotaFulfilled"));
        Assert.Equal(3240, copy.Int("DeadlineTime"));
        Assert.Equal(9, copy.Int("CurrentPlanetID"));
        Assert.Equal(1234, copy.Int("RandomSeed"));
        Assert.Equal(6, answer.Changed.Count);
        Assert.Equal(file.Document.Keys.Count() - 6, answer.Unchanged);
        Assert.Contains("credits: 603 -> 5000", answer.Done);
        Assert.Contains("moon: 71 Gordion -> 8 Titan", answer.Done);
        Assert.Equal(before, File.ReadAllBytes(file.Path));
    }

    [Fact]
    public void Credits_TakeInTheRefundTheGameWouldAdd()
    {
        var (answer, copy) = _made.Edit(new ShipEdit { Credits = 100 }, _made.PutWith("Reimburse", SaveDocument.Whole, 40));
        Assert.Equal(100, copy.Int("GroupCredits"));
        Assert.Equal(0, copy.Int("Reimburse"));
        Assert.Equal(2, answer.Changed.Count);
    }

    [Fact]
    public void ANumberTheSaveDoesNotHave_IsAdded()
    {
        var (answer, copy) = _made.Edit(new ShipEdit { Credits = 100 }, _made.Put("""{"FileGameVers":{"__type":"int","value":64}}"""));
        Assert.Equal("""{"GroupCredits":{"__type":"int","value":100},"FileGameVers":{"__type":"int","value":64}}""", copy.Write());
        Assert.Contains("credits: not in the save -> 100", answer.Done);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Days_AreTheWholeDaysTheGameCounts_WithTimeLeft(int days)
    {
        var (_, copy) = _made.Edit(new ShipEdit { Days = days }, _made.PutWith("DeadlineTime", SaveDocument.Whole, 3240));
        Assert.Equal(days, copy.Int("DeadlineTime") / 1080);
        Assert.True(copy.Int("DeadlineTime") > 0);
    }

    [Fact]
    public void Items_AddedTakenOutAndChanged_KeepTheListsInStep()
    {
        var (_, copy) = _made.Edit(new ShipEdit
        {
            SetItems = [MadeUp.Entry(new { number = 3, value = 20, detail = "Gold bar" })],
            RemoveItems = [0, 2],
            AddItems = [MadeUp.Entry(new { item = "gold bar", value = 210 }), MadeUp.Entry(new { item = "Spray paint", detail = 50, place = new[] { 1.5, 0.5, -10 } }), MadeUp.Entry(new { item = "Radar-booster" })],
        });
        Assert.Equal([59, 63, 36, 61, 57], copy.Ints(ShipItems.KindsKey));
        Assert.Equal([30, 20, 210], copy.Ints(ShipItems.ValuesKey));
        Assert.Equal([1, 36, 50, -1], copy.Ints(ShipItems.DetailsKey));
        var places = copy.Places(ShipItems.PlacesKey);
        Assert.Equal("""{"x":1,"y":1E-05,"z":-9}""", places[0].ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal("""{"x":1.5,"y":0.5,"z":-10.0}""", places[3].ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal(5, ShipItems.Read(copy).Count);
    }

    [Fact]
    public void Items_AllTakenOut_TakesOutTheKeys()
    {
        var (answer, copy) = _made.Edit(new ShipEdit { RemoveItems = [0, 1, 2, 3] });
        Assert.All(ShipItems.Keys, key => Assert.False(copy.Has(key)));
        Assert.Equal(4, answer.Changed.Count);
    }

    [Fact]
    public void Items_AddedAndTakenOutAgain_GiveTheFirstSave()
    {
        var (_, copy) = _made.Edit(new ShipEdit { AddItems = [MadeUp.Entry(new { item = "Shotgun", value = 30 })] });
        var (_, back) = _made.Edit(new ShipEdit { RemoveItems = [4] }, _made.Put(copy.Write()));
        Assert.Equal(MadeUp.Ship, back.Write());
    }

    [Fact]
    public void Furniture_Bought_IsInTheListInOrder()
    {
        var (answer, copy) = _made.Edit(new ShipEdit { Buy = ["television", "Loud horn", "Bee Suit"] });
        Assert.Equal([0, 5, 6, 18, 20, 25], copy.Ints("UnlockedShipObjects"));
        Assert.Single(answer.Changed);
    }

    [Fact]
    public void Furniture_TakenBack_TakesItsPlaceAndLuckAlong()
    {
        var (_, copy) = _made.Edit(new ShipEdit { TakeBack = ["JackOLantern"] });
        Assert.Equal([0, 5], copy.Ints("UnlockedShipObjects"));
        Assert.False(copy.Has("LuckyFurniture"));
        Assert.False(copy.Has("ShipUnlockPos_JackOLantern"));
        Assert.False(copy.Has("ShipUnlockRot_JackOLantern"));
        Assert.False(copy.Has("ShipUnlockMoved_JackOLantern"));
        Assert.False(copy.Bool("ShipUnlockStored_JackOLantern"));
    }

    public static TheoryData<string, ShipEdit> Refused => new()
    {
        { "changes nothing", new ShipEdit() },
        { "changes nothing", new ShipEdit { Credits = 603 } },
        { "from 0", new ShipEdit { Credits = -1 } },
        { "from 0 to 10000000", new ShipEdit { Credits = 10000001 } },
        { "from 0 to 1000000000", new ShipEdit { Filled = int.MaxValue } },
        { "from 0 to 1000000", Adding(new { item = "Mug", value = 1000001 }) },
        { "from 0 to 99999999", new ShipEdit { Seed = 100000000 } },
        { "days must be 0 to 3", new ShipEdit { Days = 4 } },
        { "no moon named Endor", new ShipEdit { Moon = "Endor" } },
        { "no scene for it", new ShipEdit { Moon = "Liquidation" } },
        { "no item named Sword", Adding(new { item = "Sword" }) },
        { "unused entry", Adding(new { item = "box" }) },
        { "needs a value", Adding(new { item = "Mug" }) },
        { "not scrap", Adding(new { item = "Shovel", value = 5 }) },
        { "whole number", Adding(new { item = "Mug", value = 1.5 }) },
        { "whole number", Adding(new { item = "Mug", value = 99999999999 }) },
        { "from 0 to 2", Adding(new { item = "Shotgun", value = 5, detail = 3 }) },
        { "from 0 to 100", Adding(new { item = "Weed killer", detail = 101 }) },
        { "name of the item in it", Adding(new { item = "Gift", value = 5 }) },
        { "no detail", Adding(new { item = "Mug", value = 5, detail = 1 }) },
        { "outside the ship", Adding(new { item = "Shovel", place = new[] { 0, 0.5, 0 } }) },
        { "three numbers", Adding(new { item = "Shovel", place = new[] { 0, 0.5 } }) },
        { "no colour", Adding(new { item = "Shovel", colour = "red" }) },
        { "the name of an item", Adding(new { value = 5 }) },
        { "no item 4", new ShipEdit { RemoveItems = [4] } },
        { "named twice", new ShipEdit { RemoveItems = [1, 1] } },
        { "nothing to change", new ShipEdit { SetItems = [MadeUp.Entry(new { number = 1 })] } },
        { "number must be", new ShipEdit { SetItems = [MadeUp.Entry(new { number = 4, value = 1 })] } },
        { "empty entry", new ShipEdit { Buy = [null!] } },
        { "only the first 400", new ShipEdit { AddItems = Enumerable.Repeat(MadeUp.Entry(new { item = "Shovel" }), 397).ToArray() } },
        { "already has Teleporter", new ShipEdit { Buy = ["Teleporter"] } },
        { "already has Shower", new ShipEdit { Buy = ["Shower", "Shower"] } },
        { "comes with the ship", new ShipEdit { Buy = ["Cupboard"] } },
        { "doesn't have Shower", new ShipEdit { TakeBack = ["Shower"] } },
        { "both bought and taken back", new ShipEdit { Buy = ["Shower"], TakeBack = ["Shower"] } },
        { "no furniture", new ShipEdit { Buy = ["Piano"] } },
    };

    [Theory]
    [MemberData(nameof(Refused), DisableDiscoveryEnumeration = true)]
    public void WhatCannotBeDone_IsRefusedByName_AndLeavesNoCopy(string reason, ShipEdit edit)
    {
        var refusal = Assert.Throws<ToolException>(() => _made.Edit(edit));
        Assert.Contains(reason, refusal.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_made.Copies));
    }

    [Fact]
    public void OnePartRefused_LeavesNoCopyOfTheRest()
    {
        Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { Credits = 5, Moon = "Endor" }));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_made.Copies));
    }

    [Theory]
    [InlineData("LCGeneralSaveData")]
    [InlineData("LCChallengeFile")]
    public void OtherFiles_AreReadOnly(string name)
    {
        var refusal = Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { Credits = 5 }, _made.Put(name: name)));
        Assert.Contains("read only", refusal.Message);
    }

    [Fact]
    public void ItemsOfAMod_StopItemEdits_ButNotOthers()
    {
        var file = _made.PutWith(ShipItems.KindsKey, SaveDocument.WholeList, new[] { 43, 59, 10, 120 });
        Assert.Contains("120", Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { RemoveItems = [0] }, file)).Message);
        Assert.Equal(5, _made.Edit(new ShipEdit { Credits = 5 }, file).Copy.Int("GroupCredits"));
    }

    [Fact]
    public void ListsThatDoNotAgree_StopItemEdits()
    {
        var file = _made.PutWith(ShipItems.ValuesKey, SaveDocument.WholeList, new[] { 57 });
        Assert.Contains("don't agree", Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { RemoveItems = [0] }, file)).Message);
    }

    [Fact]
    public void AnotherVersionOfTheGame_StopsWhatIsNumberedByItsLists()
    {
        _made.Put("""{"LastVerPlayed":{"__type":"int","value":82}}""", "LCGeneralSaveData");
        Assert.Contains("version 82", Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { Moon = "Titan" })).Message);
        var (answer, copy) = _made.Edit(new ShipEdit { Credits = 5 });
        Assert.Equal(5, copy.Int("GroupCredits"));
        Assert.Contains("version 82", Assert.Throws<ToolException>(() => _made.Edit(new ShipEdit { Moon = "Titan" }, SaveFile.Open(answer.Copy))).Message);
    }

    [Fact]
    public void ManyServersAtOnce_EachKeepTheirCopy()
    {
        var file = _made.Put();
        var copies = new System.Collections.Concurrent.ConcurrentBag<(int Credits, string Path)>();
        Parallel.For(0, 200, number => copies.Add((number, Editor.Edit(new SaveShelf(MadeUp.Settings(_made.Saves, _made.Copies)), file, new ShipEdit { Credits = number }).Copy)));
        Assert.All(copies, copy => Assert.Equal(copy.Credits, SaveFile.Open(copy.Path).Document.Int("GroupCredits")));
    }

    private static ShipEdit Adding(object item)
    {
        return new ShipEdit { AddItems = [MadeUp.Entry(item)] };
    }
}
