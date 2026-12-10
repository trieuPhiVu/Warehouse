using Warehouse.Domain;
using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.UnitTests.GoodsReceipts;

public class GoodsReceiptTests
{
    private static readonly Article Joghurt = new() { Id = Guid.NewGuid(), Number = "200101", Name = "Naturjoghurt 500 g" };
    private static readonly Article Milch = new() { Id = Guid.NewGuid(), Number = "200102", Name = "Vollmilch 1 l" };
    private static readonly Article Butter = new() { Id = Guid.NewGuid(), Number = "200301", Name = "Butter 250 g" };

    private static readonly IReadOnlyCollection<Article> Catalogue = [Joghurt, Milch, Butter];

    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset BookedAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly January = new(2027, 1, 10);

    // The order has yoghurt and milk, but no butter.
    private static readonly PurchaseOrder Order = PurchaseOrder.Create(
        "4500012345",
        Guid.NewGuid(),
        [new("200101", 200), new("200102", 100)],
        Catalogue,
        CreatedAt).Value;

    // ----- Creating a draft -----

    [Fact]
    public void Create_ValidLines_ReturnsDraftReceiptWithLines()
    {
        // Act
        var result = Create(Line("200101", 120, "J1201", January));

        // Assert
        Assert.True(result.IsSuccess);
        var receipt = result.Value;
        Assert.Equal(Order.Id, receipt.OrderId);
        Assert.Equal(GoodsReceiptStatus.Draft, receipt.Status);
        Assert.Equal(CreatedAt, receipt.CreatedAt);
        Assert.Null(receipt.BookedAt);

        var line = Assert.Single(receipt.Lines);
        Assert.Equal(Joghurt.Id, line.ArticleId);
        Assert.Equal(120, line.QuantityReceived);
        Assert.Equal("J1201", line.BatchNumber);
        Assert.Equal(January, line.BestBeforeDate);
    }

    // Decision S05-1: one line per (article, batch), unlike the order.
    [Fact]
    public void Create_TwoBatchesOfSameArticle_ReturnsBothLines()
    {
        var result = Create(
            Line("200101", 120, "J1201", January),
            Line("200101", 80, "J1202", January));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);
    }

    [Fact]
    public void Create_SameArticleAndBatchTwice_ReturnsDuplicateLineError()
    {
        var result = Create(
            Line("200101", 120, "J1201", January),
            Line("200101", 80, "J1201", January));

        AssertSingleError(GoodsReceiptErrors.DuplicateLineCode, result);
    }

    // Batch numbers are only unique per article: each producer assigns its own.
    [Fact]
    public void Create_SameBatchOnDifferentArticles_ReturnsBothLines()
    {
        var result = Create(
            Line("200101", 120, "J1201", January),
            Line("200102", 100, "J1201", January));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);
    }

    // Lower bound; catches a "<= 1" typo that 0 and -5 would not.
    [Fact]
    public void Create_QuantityOne_ReturnsSuccess()
    {
        var result = Create(Line("200101", 1, "J1201", January));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, Assert.Single(result.Value.Lines).QuantityReceived);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankBatchNumber_ReturnsBatchRequiredError(string batch)
    {
        var result = Create(Line("200101", 120, batch, January));

        AssertSingleError(GoodsReceiptErrors.BatchRequiredCode, result);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void Create_BatchNumberLength_AcceptsUpToTwentyCharacters(int length, bool valid)
    {
        var result = Create(Line("200101", 120, new string('J', length), January));

        Assert.Equal(valid, result.IsSuccess);
        if (!valid)
        {
            AssertSingleError(GoodsReceiptErrors.BatchTooLongCode, result);
        }
    }

    [Fact]
    public void Create_MissingBestBeforeDate_ReturnsBestBeforeDateRequiredError()
    {
        var result = Create(Line("200101", 120, "J1201", null));

        AssertSingleError(GoodsReceiptErrors.BestBeforeDateRequiredCode, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_NonPositiveQuantity_ReturnsInvalidQuantityError(int quantity)
    {
        var result = Create(Line("200101", quantity, "J1201", January));

        AssertSingleError(GoodsReceiptErrors.InvalidQuantityCode, result);
    }

    // Week-1-Spec rule 2: butter exists in the catalogue but was not ordered; 999001 does not exist.
    [Theory]
    [InlineData("200301")]
    [InlineData("999001")]
    public void Create_ArticleNotOnOrder_ReturnsArticleNotOnOrderError(string articleNumber)
    {
        var result = Create(Line(articleNumber, 30, "S0901", January));

        AssertSingleError(GoodsReceiptErrors.ArticleNotOnOrderCode, result);
    }

    [Fact]
    public void Create_NoLines_ReturnsNoLinesError()
    {
        var result = Create();

        AssertSingleError(GoodsReceiptErrors.NoLinesCode, result);
    }

    // Decision S05-4: surplus and a short best-before date are still received.
    [Fact]
    public void Create_SurplusWithShortBestBeforeDate_ReturnsSuccess()
    {
        var result = Create(Line("200102", 110, "M1130", new DateOnly(2026, 12, 18)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_SeveralProblems_ReturnsAllErrors()
    {
        var result = Create(
            Line("200101", 0, "", null),
            Line("999001", 30, "S0901", January));

        Assert.True(result.IsFailure);
        string[] expected =
        [
            GoodsReceiptErrors.InvalidQuantityCode,
            GoodsReceiptErrors.BatchRequiredCode,
            GoodsReceiptErrors.BestBeforeDateRequiredCode,
            GoodsReceiptErrors.ArticleNotOnOrderCode,
        ];
        Assert.Equal(expected.Order(), result.Errors.Select(e => e.Code).Order());
    }

    // ----- Booking -----

    [Fact]
    public void Book_DraftReceipt_MarksReceiptBooked()
    {
        var receipt = Create(Line("200101", 120, "J1201", January)).Value;

        var result = receipt.Book(BookedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal(GoodsReceiptStatus.Booked, receipt.Status);
        Assert.Equal(BookedAt, receipt.BookedAt);
    }

    [Fact]
    public void Book_DraftReceipt_ReturnsOneMovementPerLine()
    {
        var receipt = Create(
            Line("200101", 120, "J1201", January),
            Line("200101", 80, "J1202", new DateOnly(2026, 12, 20))).Value;

        var movements = receipt.Book(BookedAt).Value;

        Assert.All(movements, m =>
        {
            Assert.NotEqual(Guid.Empty, m.Id);
            Assert.Equal(Joghurt.Id, m.ArticleId);
            Assert.Equal(receipt.Id, m.ReceiptId);
            Assert.Equal(BookedAt, m.CreatedAt);
        });
        Assert.Equal(
            [("J1201", January, 120), ("J1202", new DateOnly(2026, 12, 20), 80)],
            movements.Select(m => (m.BatchNumber, m.BestBeforeDate, m.QuantityDelta)).Order());
    }

    // Booking twice must not produce a second set of movements.
    [Fact]
    public void Book_AlreadyBooked_ReturnsAlreadyBookedError()
    {
        var receipt = Create(Line("200101", 120, "J1201", January)).Value;
        receipt.Book(BookedAt);

        var result = receipt.Book(BookedAt.AddHours(1));

        AssertSingleError(GoodsReceiptErrors.AlreadyBookedCode, result);
        Assert.Equal(BookedAt, receipt.BookedAt);
    }

    private static GoodsReceiptLineInput Line(
        string articleNumber, int quantity, string batch, DateOnly? bestBefore) =>
        new(articleNumber, quantity, batch, bestBefore);

    private static Domain.Common.Result<GoodsReceipt> Create(params GoodsReceiptLineInput[] lines) =>
        GoodsReceipt.Create(Order, lines, Catalogue, CreatedAt);

    private static void AssertSingleError<T>(string code, Domain.Common.Result<T> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, Assert.Single(result.Errors).Code);
    }
}
