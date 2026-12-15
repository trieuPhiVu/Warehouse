using Warehouse.Domain.Stock;

namespace Warehouse.UnitTests.GoodsIssues;

// S07: the FEFO rule on its own (first expired, first out), without any database.
public class FefoTests
{
    private static readonly Guid ArticleId = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateOnly Early = new(2027, 1, 10);
    private static readonly DateOnly Late = new(2027, 2, 1);

    [Fact]
    public void Allocate_BatchesInAnyOrder_PicksEarliestBestBeforeFirst()
    {
        var result = Allocate(50, Batch("J2", Late, 100), Batch("J1", Early, 100));

        var pick = Assert.Single(result.Value);
        Assert.Equal(new BatchPick("J1", Early, 50), pick);
    }

    [Fact]
    public void Allocate_SameBestBeforeDate_PicksLowerBatchNumberFirst()
    {
        var result = Allocate(10, Batch("J1202", Early, 100), Batch("J1201", Early, 100));

        var pick = Assert.Single(result.Value);
        Assert.Equal("J1201", pick.BatchNumber);
    }

    [Fact]
    public void Allocate_QuantityWithinFirstBatch_TakesOnlyWhatIsNeeded()
    {
        var result = Allocate(30, Batch("J1", Early, 100), Batch("J2", Late, 100));

        var pick = Assert.Single(result.Value);
        Assert.Equal(new BatchPick("J1", Early, 30), pick);
    }

    [Fact]
    public void Allocate_QuantityExceedsFirstBatch_TakesFirstCompletelyAndPartOfNext()
    {
        var result = Allocate(70, Batch("J2", Late, 100), Batch("J1", Early, 40));

        Assert.Equal(
            [new BatchPick("J1", Early, 40), new BatchPick("J2", Late, 30)],
            result.Value);
    }

    [Fact]
    public void Allocate_QuantityEqualsAllStock_TakesEveryBatchCompletely()
    {
        var result = Allocate(140, Batch("J1", Early, 40), Batch("J2", Late, 100));

        Assert.Equal(
            [new BatchPick("J1", Early, 40), new BatchPick("J2", Late, 100)],
            result.Value);
    }

    [Fact]
    public void Allocate_EmptyBatch_IsNotPicked()
    {
        var result = Allocate(10, Batch("J1", Early, 0), Batch("J2", Late, 50));

        var pick = Assert.Single(result.Value);
        Assert.Equal("J2", pick.BatchNumber);
    }

    [Fact]
    public void Allocate_ExpiredBatch_IsSkippedEvenIfItIsTheEarliest()
    {
        var yesterday = Today.AddDays(-1);

        var result = Allocate(30, Batch("OLD", yesterday, 100), Batch("J2", Late, 50));

        var pick = Assert.Single(result.Value);
        Assert.Equal(new BatchPick("J2", Late, 30), pick);
    }

    [Fact]
    public void Allocate_BatchExpiresToday_IsStillPicked()
    {
        var result = Allocate(30, Batch("J1", Today, 100));

        var pick = Assert.Single(result.Value);
        Assert.Equal(new BatchPick("J1", Today, 30), pick);
    }

    [Fact]
    public void Allocate_OnlyExpiredBatchesLeft_ReturnsInsufficientWithNothingAvailable()
    {
        var result = Allocate(1, Batch("OLD", Today.AddDays(-1), 100));

        var error = Assert.Single(result.Errors);
        Assert.Equal(StockErrors.InsufficientCode, error.Code);
        Assert.Contains("200101", error.Message);
        Assert.Contains("0 available", error.Message);
    }

    // Expired stock is not available: 5 (expired) + 10 (valid) means 10 available, not 15.
    [Fact]
    public void Allocate_MoreThanInStock_ReturnsInsufficientNamingArticleNeededAndAvailable()
    {
        var result = Allocate(12, Batch("OLD", Today.AddDays(-1), 5), Batch("J1", Early, 10));

        var error = Assert.Single(result.Errors);
        Assert.Equal(StockErrors.InsufficientCode, error.Code);
        Assert.Contains("200101", error.Message);
        Assert.Contains("12 needed", error.Message);
        Assert.Contains("10 available", error.Message);
    }

    private static StockBatch Batch(string number, DateOnly bestBefore, int quantity) =>
        new(ArticleId, number, bestBefore, quantity);

    private static Domain.Common.Result<IReadOnlyList<BatchPick>> Allocate(int quantity, params StockBatch[] batches) =>
        Fefo.Allocate("200101", batches, quantity, Today);
}
