using Warehouse.Domain;
using Warehouse.Domain.Common;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.Stock;

namespace Warehouse.UnitTests.GoodsIssues;

// S07: creating a goods issue: validation, merging duplicate articles, all-or-nothing.
public class GoodsIssueTests
{
    private static readonly Article Joghurt = new() { Id = Guid.NewGuid(), Number = "200101", Name = "Naturjoghurt 500 g" };
    private static readonly Article Milch = new() { Id = Guid.NewGuid(), Number = "200102", Name = "Vollmilch 1 l" };

    private static readonly IReadOnlyCollection<Article> Catalogue = [Joghurt, Milch];

    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Jan10 = new(2027, 1, 10);
    private static readonly DateOnly Jan12 = new(2027, 1, 12);

    [Fact]
    public void Create_ValidLine_ReturnsIssueWithOneLinePerBatchTaken()
    {
        var result = Create(
            [Line("200101", 70)],
            Batch(Joghurt, "J1201", Jan10, 40), Batch(Joghurt, "J1202", Jan12, 100));

        Assert.True(result.IsSuccess);
        var issue = result.Value;
        Assert.Equal("Gasthaus Zur Linde", issue.CustomerName);
        Assert.Equal(CreatedAt, issue.CreatedAt);
        Assert.Equal(
            [
                new GoodsIssueLine(Joghurt.Id, "J1201", Jan10, 40),
                new GoodsIssueLine(Joghurt.Id, "J1202", Jan12, 30),
            ],
            issue.Lines);
    }

    [Fact]
    public void Create_TwoArticles_TakesEachFromItsOwnBatches()
    {
        var result = Create(
            [Line("200101", 10), Line("200102", 20)],
            Batch(Joghurt, "J1201", Jan10, 40), Batch(Milch, "M1130", Jan12, 50));

        Assert.Equal(
            [
                new GoodsIssueLine(Joghurt.Id, "J1201", Jan10, 10),
                new GoodsIssueLine(Milch.Id, "M1130", Jan12, 20),
            ],
            result.Value.Lines);
    }

    // Two lines for one article are added up first, then FEFO runs once. Run per line, both
    // lines would see batch A with 10 and take 5 + 8 from it, driving A to -3.
    [Fact]
    public void Create_SameArticleTwice_MergesLinesBeforeChoosingBatches()
    {
        var result = Create(
            [Line("200101", 5), Line("200101", 8)],
            Batch(Joghurt, "A", Jan10, 10), Batch(Joghurt, "B", Jan12, 20));

        Assert.Equal(
            [
                new GoodsIssueLine(Joghurt.Id, "A", Jan10, 10),
                new GoodsIssueLine(Joghurt.Id, "B", Jan12, 3),
            ],
            result.Value.Lines);
    }

    [Fact]
    public void Create_SameArticleTwiceTogetherOverStock_ReturnsInsufficientForTheSum()
    {
        var result = Create(
            [Line("200101", 6), Line("200101", 6)],
            Batch(Joghurt, "A", Jan10, 10));

        var error = Assert.Single(result.Errors);
        Assert.Equal(StockErrors.InsufficientCode, error.Code);
        Assert.Contains("12 needed", error.Message);
        Assert.Contains("10 available", error.Message);
    }

    // All or nothing: no GoodsIssue comes back when one line is short, so nothing can be written.
    [Fact]
    public void Create_OneLineShort_FailsTheWholeIssue()
    {
        var result = Create(
            [Line("200101", 10), Line("200102", 60)],
            Batch(Joghurt, "J1201", Jan10, 40), Batch(Milch, "M1130", Jan12, 50));

        Assert.True(result.IsFailure);
        var error = Assert.Single(result.Errors);
        Assert.Equal(StockErrors.InsufficientCode, error.Code);
        Assert.Contains("200102", error.Message);
    }

    // Quantities are checked per line before merging: +10 and -10 must not cancel out to 0.
    [Fact]
    public void Create_PositiveAndNegativeLineOfSameArticle_ReturnsInvalidQuantity()
    {
        var result = Create(
            [Line("200101", 10), Line("200101", -10)],
            Batch(Joghurt, "A", Jan10, 40));

        AssertSingleError(GoodsIssueErrors.InvalidQuantityCode, result);
    }

    [Fact]
    public void Create_ZeroQuantity_ReturnsInvalidQuantity()
    {
        var result = Create([Line("200101", 0)], Batch(Joghurt, "A", Jan10, 40));

        AssertSingleError(GoodsIssueErrors.InvalidQuantityCode, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankCustomerName_ReturnsCustomerRequired(string? customer)
    {
        var result = GoodsIssue.Create(
            customer, [Line("200101", 5)], Catalogue, [Batch(Joghurt, "A", Jan10, 40)], Today, CreatedAt);

        AssertSingleError(GoodsIssueErrors.CustomerRequiredCode, result);
    }

    [Fact]
    public void Create_NoLines_ReturnsNoLines()
    {
        var result = Create([], Batch(Joghurt, "A", Jan10, 40));

        AssertSingleError(GoodsIssueErrors.NoLinesCode, result);
    }

    [Fact]
    public void Create_UnknownArticle_ReturnsArticleNotFound()
    {
        var result = Create([Line("999001", 5)], Batch(Joghurt, "A", Jan10, 40));

        AssertSingleError(GoodsIssueErrors.ArticleNotFoundCode, result);
    }

    private static GoodsIssueLineInput Line(string article, int quantity) => new(article, quantity);

    private static StockBatch Batch(Article article, string number, DateOnly bestBefore, int quantity) =>
        new(article.Id, number, bestBefore, quantity);

    private static Result<GoodsIssue> Create(GoodsIssueLineInput[] lines, params StockBatch[] stock) =>
        GoodsIssue.Create("Gasthaus Zur Linde", lines, Catalogue, stock, Today, CreatedAt);

    private static void AssertSingleError(string code, Result<GoodsIssue> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, Assert.Single(result.Errors).Code);
    }
}
