using System.Numerics;
using Live.Tools.Thinking;

namespace Live.Tests;

public class TrailTests
{
    [Fact]
    public void TheWayWalked_LeadsBack_WhereNoStepSeemsOpen()
    {
        var ground = new KnownGround((_, _) => false);
        for (var x = 0f; x < 10; x += 0.7f)
        {
            ground.Stand(new Vector3(x, 0, 0));
        }

        Assert.NotNull(ground.Way(new Vector3(9.8f, 0, 0), Vector3.Zero, false, []));
    }

    [Fact]
    public void AFall_IsNoWayBack()
    {
        var ground = new KnownGround((_, _) => false);
        ground.Stand(Vector3.Zero);
        ground.Stand(new Vector3(0.8f, -4, 0));

        Assert.Null(ground.Way(new Vector3(0.8f, -4, 0), Vector3.Zero, false, []));
    }
}
