using Live.Tools.Thinking;

namespace Live.Tests;

public class SellingTests
{
    [Fact]
    public void Selling_BringsWhatIsWanted_WithTheLeastLeftOver()
    {
        var worth = new[] { 80, 31, 20, 52, 12, 14 };

        var sold = Selling.Choose(worth, 1, 130);

        Assert.Equal(131, sold.Sum(i => worth[i]));
    }

    [Fact]
    public void WhereItIsNotEnough_EverythingGoes()
    {
        Assert.Equal(3, Selling.Choose([20, 30, 40], 0.77f, 130).Count);
    }

    [Fact]
    public void ALowerRate_TakesMorePieces()
    {
        var worth = new[] { 50, 50, 50, 50, 50, 50 };

        Assert.Equal(6, Selling.Choose(worth, 0.5f, 130).Count);
        Assert.Equal(3, Selling.Choose(worth, 1, 130).Count);
    }

    [Fact]
    public void WithTheQuotaMet_NothingGoes()
    {
        Assert.Empty(Selling.Choose([20, 30], 1, 0));
    }
}
