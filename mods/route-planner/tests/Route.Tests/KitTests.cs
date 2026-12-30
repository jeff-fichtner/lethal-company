using Route.Guide.Thinking;

namespace Route.Tests;

public class KitTests
{
    [Fact]
    public void WhatIsCarriedOutOfTheShip_IsKitAndWhatIsFoundLaterIsNot()
    {
        var kit = new Kit();
        kit.Look(true, [1]);
        kit.Look(false, [1]);
        kit.Look(false, [1, 2]);

        Assert.True(kit.Has(1));
        Assert.False(kit.Has(2));
    }

    [Fact]
    public void AboardWithALoad_ItIsStillALoad()
    {
        var kit = new Kit();
        kit.Look(false, [2]);
        kit.Look(true, [2]);

        Assert.False(kit.Has(2));
    }

    [Fact]
    public void ALoadCarriedAboardAndOutAgain_IsStillALoad()
    {
        var kit = new Kit();
        kit.Look(false, [2]);
        kit.Look(true, [2]);
        kit.Look(false, [2]);
        kit.Look(true, [2]);
        kit.Look(false, [2]);

        Assert.False(kit.Has(2));
    }

    [Fact]
    public void ALoadPutDownAboardAndTakenUpAgain_IsKit()
    {
        var kit = new Kit();
        kit.Look(false, [2]);
        kit.Look(true, [2]);
        kit.Look(true, []);
        kit.Look(true, [2]);
        kit.Look(false, [2]);

        Assert.True(kit.Has(2));
    }

    [Fact]
    public void OncePutDown_ItIsNoLongerKit()
    {
        var kit = new Kit();
        kit.Look(true, [1]);
        kit.Look(false, [1]);
        kit.Look(false, []);
        kit.Look(false, [1]);

        Assert.False(kit.Has(1));
    }
}
