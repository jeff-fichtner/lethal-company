using Live.Tools.Thinking;

namespace Live.Tests;

public class HappeningsTests
{
    [Fact]
    public void NothingChanged_TellsNothing()
    {
        Assert.Empty(Happenings.Between(Landed(), Landed()));
    }

    [Fact]
    public void ADay_IsToldStepByStep()
    {
        var feed = new Feed();
        Glance[] day =
        [
            Landed(g => { g.Phase = "orbit"; g.Hour = null; }),
            Landed(g => { g.Phase = "landing"; g.Hour = null; }),
            Landed(),
            Landed(g => g.Area = "outside"),
            Landed(g => { g.Area = "inside"; g.Hour = 9; }),
            Landed(g => { g.Area = "inside"; g.Hour = 9; g.Carried = new Dictionary<int, string> { [7] = "Flask (21)" }; }),
            Landed(g => { g.Hour = 9; g.Carried = new Dictionary<int, string> { [7] = "Flask (21)" }; }),
            Landed(g => { g.Hour = 9; g.ShipScrap = 21; }),
        ];

        foreach (var (before, now) in day.Zip(day.Skip(1)))
        {
            foreach (var happening in Happenings.Between(before, now))
            {
                feed.Add(happening, "");
            }
        }

        Assert.Equal(
            [
                "landing on 41 Experimentation, weather None, 3 days left",
                "landed on 41 Experimentation, weather None, 3 days left",
                "08:00",
                "ship -> outside",
                "outside -> inside",
                "09:00",
                "Took Flask (21)",
                "inside -> ship",
                "Let go of Flask (21), ship",
                "Scrap aboard 0 -> 21",
            ],
            feed.After(0).Select(e => e.What));
        Assert.All(feed.After(0), e => Assert.Contains(e.Kind, Happenings.Kinds));
    }

    [Fact]
    public void ADeath_SaysWhereAndWithWhat_AndNotThatTheItemsFell()
    {
        var before = Landed(g => { g.Area = "inside"; g.Carried = new Dictionary<int, string> { [7] = "Flask (21)" }; });
        var now = Landed(g => { g.Alive = false; g.Health = 0; });

        var happening = Assert.Single(Happenings.Between(before, now));

        Assert.Equal("death", happening.Kind);
        Assert.Equal("The player died, inside, with Flask (21)", happening.What);
    }

    [Theory]
    [InlineData(null, false, "Thumper is near")]
    [InlineData(null, true, "Thumper is after the player")]
    [InlineData(false, true, "Thumper is after the player")]
    [InlineData(true, false, "Thumper gave up")]
    [InlineData(true, null, "Thumper is gone")]
    [InlineData(true, true, null)]
    public void AMonster_IsToldWhenItComesHuntsStopsAndGoes(bool? before, bool? now, string? told)
    {
        var what = Happenings.Between(Landed(g => g.Monsters = One(before)), Landed(g => g.Monsters = One(now))).Select(h => h.What);

        Assert.Equal(told == null ? [] : [told], what);

        static Dictionary<int, Monster> One(bool? hunting) => hunting == null ? [] : new() { [3] = new Monster("Thumper", hunting.Value) };
    }

    [Theory]
    [InlineData(0, 130, 1, 236, "Quota 1 met; the next is 236")]
    [InlineData(3, 400, 0, 130, "Fired after 3 quotas; the first is 130")]
    [InlineData(1, 236, 1, 236, "Sold 50 of 236")]
    public void TheQuota_IsToldWhenSoldToMetOrMissed(int doneBefore, int quotaBefore, int done, int quota, string told)
    {
        var before = Landed(g => { g.QuotasDone = doneBefore; g.Quota = quotaBefore; });
        var now = Landed(g => { g.QuotasDone = done; g.Quota = quota; g.Sold = 50; });

        Assert.Equal(told, Assert.Single(Happenings.Between(before, now)).What);
    }

    [Fact]
    public void TheCrew_IsToldByName()
    {
        var what = Happenings.Between(Landed(g => g.Crew = ["Ann", "Bo"]), Landed(g => g.Crew = ["Bo", "Cy"])).Select(h => h.What);

        Assert.Equal(["Ann died or left", "Cy is here"], what);
    }

    [Fact]
    public void Reading_GoesOnFromTheLastNumber()
    {
        var feed = Filled(5);

        Assert.Equal([4, 5], feed.After(3).Select(e => e.Number));
        Assert.Empty(feed.After(5));
        Assert.Equal(0, feed.Lost(3));
    }

    [Fact]
    public void Reading_ByKind_LeavesOutTheOthers()
    {
        var feed = Filled(2);
        feed.Add(new Happening("death", "The player died"), "09:00");

        Assert.Equal([3], feed.After(0, ["death"]).Select(e => e.Number));
    }

    [Fact]
    public void ReadingLate_TellsHowManyAreLost()
    {
        var feed = Filled(Feed.Kept + 10);

        Assert.Equal(Feed.Kept, feed.After(0).Count);
        Assert.Equal(10, feed.Lost(0));
        Assert.Equal(0, feed.Lost(10));
    }

    [Fact]
    public void ANumberFromBeforeAReload_GetsEverything()
    {
        Assert.Equal([1, 2], Filled(2).After(40).Select(e => e.Number));
    }

    [Theory]
    [InlineData(true, false, true, false, null)]
    [InlineData(false, false, true, false, "host")]
    [InlineData(true, true, true, false, "challenge")]
    [InlineData(true, false, false, false, "orbit only")]
    [InlineData(true, false, true, true, "loading")]
    public void Saving_IsRefusedWhereTheGameWouldWriteNothing(bool hosts, bool challenge, bool inOrbit, bool loading, string? why)
    {
        var refusal = Saving.Refusal(hosts, challenge, inOrbit, loading);

        Assert.True(why == null ? refusal == null : refusal!.Contains(why), refusal);
    }

    private static Feed Filled(int count)
    {
        var feed = new Feed();
        for (var i = 0; i < count; i++)
        {
            feed.Add(new Happening("hour", "09:00"), "09:00");
        }
        return feed;
    }

    private static Glance Landed(Action<Glance>? change = null)
    {
        var glance = new Glance
        {
            Phase = "landed",
            Moon = "41 Experimentation",
            Weather = "None",
            Hour = 8,
            Alive = true,
            Health = 100,
            Area = "ship",
            Credits = 60,
            Quota = 130,
            DaysLeft = 3,
        };
        change?.Invoke(glance);
        return glance;
    }
}
