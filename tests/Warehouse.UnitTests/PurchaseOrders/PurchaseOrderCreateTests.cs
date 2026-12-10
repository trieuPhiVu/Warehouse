using Warehouse.Domain;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.UnitTests.PurchaseOrders;

public class PurchaseOrderCreateTests
{
    private static readonly Guid WeidenhofId = new("11111111-0000-0000-0000-000000000001");

    private static readonly Article Joghurt = new() { Id = Guid.NewGuid(), Number = "200101", Name = "Naturjoghurt 500 g" };
    private static readonly Article Milch = new() { Id = Guid.NewGuid(), Number = "200102", Name = "Vollmilch 1 l" };
    private static readonly Article Butter = new() { Id = Guid.NewGuid(), Number = "200301", Name = "Butter 250 g" };

    private static readonly IReadOnlyCollection<Article> Catalogue = [Joghurt, Milch, Butter];

    // Fixed time for tests that do not check creation time; only the argument list needs it.
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    // A1: sample order 4500012345 from Domain-Lebensmittel.md
    [Fact]
    public void Create_ValidLines_ReturnsOrderWithLines()
    {
        // Arrange
        PurchaseOrderLineInput[] lines =
        [
            new("200101", 200),
            new("200102", 100),
            new("200301", 50),
        ];

        // Act
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, lines, Catalogue, CreatedAt);

        // Assert
        Assert.True(result.IsSuccess);
        var order = result.Value;
        Assert.NotEqual(Guid.Empty, order.Id);
        Assert.Equal("4500012345", order.Number);
        Assert.Equal(WeidenhofId, order.SupplierId);
        Assert.Collection(order.Lines,
            l => { Assert.Equal(Joghurt.Id, l.ArticleId); Assert.Equal(200, l.QuantityOrdered); },
            l => { Assert.Equal(Milch.Id, l.ArticleId); Assert.Equal(100, l.QuantityOrdered); },
            l => { Assert.Equal(Butter.Id, l.ArticleId); Assert.Equal(50, l.QuantityOrdered); });
    }

    // S04: created_at column (Week-1-Spec); the caller passes the time, so Domain needs no clock
    [Fact]
    public void Create_ValidInput_SetsCreatedAt()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.Zero);

        // Act
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [new("200101", 200)], Catalogue, createdAt);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(createdAt, result.Value.CreatedAt);
    }

    // A2
    [Fact]
    public void Create_NoLines_ReturnsNoLinesError()
    {
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [], Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == PurchaseOrderErrors.NoLinesCode);
    }

    // A3, A4
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_NonPositiveQuantity_ReturnsInvalidQuantityError(int quantity)
    {
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [new("200101", quantity)], Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        var error = Assert.Single(result.Errors);
        Assert.Equal(PurchaseOrderErrors.InvalidQuantityCode, error.Code);
    }

    // B3: lower bound; catches a "> 1" typo that 0 and -5 would not
    [Fact]
    public void Create_QuantityOne_ReturnsSuccess()
    {
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [new("200101", 1)], Catalogue, CreatedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, Assert.Single(result.Value.Lines).QuantityOrdered);
    }

    // A5: "Sahne 200 ml" from sample delivery note LS-0104 is not in the catalogue
    [Fact]
    public void Create_UnknownArticle_ReturnsUnknownArticleErrorNamingTheNumber()
    {
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [new("999001", 30)], Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        var error = Assert.Single(result.Errors);
        Assert.Equal(PurchaseOrderErrors.UnknownArticleCode, error.Code);
        Assert.Contains("999001", error.Message);
    }

    // Decision 3a: exact match; trimming input is the API's job
    [Fact]
    public void Create_ArticleNumberWithSurroundingSpaces_ReturnsUnknownArticleError()
    {
        var result = PurchaseOrder.Create("4500012345", WeidenhofId, [new(" 200101 ", 10)], Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(PurchaseOrderErrors.UnknownArticleCode, Assert.Single(result.Errors).Code);
    }

    // B1: one bad line rejects the whole order, never a partial order
    [Fact]
    public void Create_OneInvalidLineAmongValidLines_ReturnsFailure()
    {
        PurchaseOrderLineInput[] lines = [new("200101", 200), new("200102", 0), new("200301", 50)];

        var result = PurchaseOrder.Create("4500012345", WeidenhofId, lines, Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(PurchaseOrderErrors.InvalidQuantityCode, Assert.Single(result.Errors).Code);
    }

    // B2
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankNumber_ReturnsNumberRequiredError(string number)
    {
        var result = PurchaseOrder.Create(number, WeidenhofId, [new("200101", 200)], Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        Assert.Equal(PurchaseOrderErrors.NumberRequiredCode, Assert.Single(result.Errors).Code);
    }

    // S04: the column holds 20 characters, so the rule lives here and is reported with the others
    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void Create_NumberLength_AcceptsUpToTwentyCharacters(int length, bool valid)
    {
        var result = PurchaseOrder.Create(
            new string('4', length), WeidenhofId, [new("200101", 200)], Catalogue, CreatedAt);

        Assert.Equal(valid, result.IsSuccess);
        if (!valid)
        {
            Assert.Equal(PurchaseOrderErrors.NumberTooLongCode, Assert.Single(result.Errors).Code);
        }
    }

    // Decision 1a: one line per article, so S05 can compare receipt and order per article
    [Fact]
    public void Create_SameArticleOnTwoLines_ReturnsDuplicateArticleError()
    {
        PurchaseOrderLineInput[] lines = [new("200101", 100), new("200101", 50)];

        var result = PurchaseOrder.Create("4500012345", WeidenhofId, lines, Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        var error = Assert.Single(result.Errors);
        Assert.Equal(PurchaseOrderErrors.DuplicateArticleCode, error.Code);
        Assert.Contains("200101", error.Message);
    }

    // Decision 2b: collect every error, so the API can report them all in one response
    [Fact]
    public void Create_SeveralProblems_ReturnsAllErrors()
    {
        PurchaseOrderLineInput[] lines = [new("200101", 0), new("999001", 30)];

        var result = PurchaseOrder.Create("", WeidenhofId, lines, Catalogue, CreatedAt);

        Assert.True(result.IsFailure);
        // Order() on both sides: the test checks which errors, not in what order they come.
        string[] expected =
        [
            PurchaseOrderErrors.NumberRequiredCode,
            PurchaseOrderErrors.InvalidQuantityCode,
            PurchaseOrderErrors.UnknownArticleCode,
        ];
        Assert.Equal(expected.Order(), result.Errors.Select(e => e.Code).Order());
    }
}
