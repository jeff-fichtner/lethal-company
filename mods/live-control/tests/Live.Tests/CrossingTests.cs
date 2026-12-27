using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

public class CrossingTests
{
    private static readonly Vector3 Below = new(0, 0, 0);

    // A wall along x = 10 that no walk crosses; the ground behind it lies higher.
    private static readonly Vector3 Behind = new(20, 3, 0);

    [Theory]
    [InlineData(1.3f, false, false, true)]
    [InlineData(2.2f, true, true, true)]
    [InlineData(3f, false, false, false)]
    [InlineData(-8.5f, false, true, true)]
    [InlineData(-17f, false, false, false)]
    [InlineData(8.5f, true, false, true)]
    [InlineData(8.5f, true, true, false)]
    public void APersonJumpsALittle_FallsALot_AndClimbsWithAFreeHand(float up, bool ladder, bool bothHands, bool passable)
    {
        Assert.Equal(passable, new Crossing(Below, new Vector3(1, up, 0), ladder).Passable(bothHands));
    }

    [Theory]
    [InlineData(2f, 0f, true)]
    [InlineData(5.5f, 0f, false)]
    [InlineData(3f, 0f, false)]
    [InlineData(3f, -3.5f, true)]
    [InlineData(1f, 2.2f, true)]
    [InlineData(2f, 2.2f, false)]
    public void APersonJumpsAGap_OnlyAsWideAsAWalkCarriesThem(float gap, float up, bool passable)
    {
        Assert.Equal(passable, new Crossing(Below, new Vector3(gap + 1, up, 0), gap: gap).Passable(bothHands: false));
    }

    [Theory]
    [InlineData(2.3f, true)]
    [InlineData(3f, false)]
    public void APersonJumpsARail_OnlyAsHighAsTheFeetGet(float barrier, bool passable)
    {
        Assert.Equal(passable, new Crossing(Below, new Vector3(3, 1, 0), barrier: barrier).Passable(bothHands: false));
    }

    [Fact]
    public void ALadderThatTakesFullHands_IsOpenToThem()
    {
        Assert.True(new Crossing(Below, new Vector3(0, 4, 0), ladder: true, ladderWithFullHands: true).Passable(bothHands: true));
    }

    [Fact]
    public void WhereOnlySmallMonstersFit_NobodyGoes()
    {
        Assert.False(new Crossing(Below, new Vector3(1, 0, 0), tight: true).Passable(bothHands: false));
    }

    [Fact]
    public void AWay_IsClosedInTheDirectionOfTheClosedCrossingOnly()
    {
        var wall = new Crossing(new Vector3(9, 0, 0), new Vector3(11, 3, 0));

        Assert.False(Crossings.Leads([Below, new Vector3(9, 0.2f, 0.1f), new Vector3(11, 3, 0), Behind], [wall]));
        Assert.True(Crossings.Leads([Behind, new Vector3(11, 3, 0), new Vector3(9, 0, 0), Below], [wall]));
    }

    [Fact]
    public void TheShortestWay_TakesTheNearestOpenCrossing()
    {
        var near = new Crossing(new Vector3(9, 0, 5), new Vector3(11, 1, 5));
        var far = new Crossing(new Vector3(9, 0, 50), new Vector3(11, 1, 50));

        var way = Crossings.Shortest(Below, Behind, [far, near], Walk)!;

        Assert.Equal([Below, near.From, near.To, Behind], way);
    }

    [Fact]
    public void WhereTheWayIsKnownToBeShort_FarCrossingsAreNotLookedAt()
    {
        var near = new Crossing(new Vector3(9, 0, 5), new Vector3(11, 1, 5));
        var far = new Crossing(new Vector3(9, 0, 50), new Vector3(11, 1, 50));
        var asked = new List<Vector3>();

        var way = Crossings.Shortest(Below, Behind, [far, near], (a, b) => { asked.Add(b); return Walk(a, b); }, most: 40)!;

        Assert.Equal([Below, near.From, near.To, Behind], way);
        Assert.DoesNotContain(far.From, asked);
    }

    [Fact]
    public void AWay_LeadsOverSeveralCrossings()
    {
        // From the low ground onto a bridge between x = 10 and x = 15, and down on its other side.
        var up = new Crossing(new Vector3(9, 0, 30), new Vector3(11, 1, 30));
        var down = new Crossing(new Vector3(14, 1, -30), new Vector3(16, -8, -30));

        var way = Crossings.Shortest(Below, new Vector3(20, -8, 0), [down, up], (a, b) => Piece(a) == Piece(b) ? [a, b] : null)!;

        Assert.Equal([Below, up.From, up.To, down.From, down.To, new Vector3(20, -8, 0)], way);

        static int Piece(Vector3 at) => at.X < 10 ? 0 : at.X < 15 ? 1 : 2;
    }

    [Fact]
    public void WithoutAnOpenCrossing_NoWayLeads()
    {
        Assert.Null(Crossings.Shortest(Below, Behind, [], Walk));
        Assert.Equal([Below, new Vector3(5, 0, 5)], Crossings.Shortest(Below, new Vector3(5, 0, 5), [], Walk));
    }

    private static IReadOnlyList<Vector3>? Walk(Vector3 from, Vector3 to)
    {
        return from.X < 10 == to.X < 10 ? [from, to] : null;
    }
}
