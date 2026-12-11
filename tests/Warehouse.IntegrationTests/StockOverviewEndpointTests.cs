using System.Net.Http.Json;
using System.Text.Json;

namespace Warehouse.IntegrationTests;

// S06: GET /stock over real HTTP and real PostgreSQL. Responses are read as raw JSON,
// so the tests pin down the wire contract.
public sealed class StockOverviewEndpointTests : StockEndpointTestBase
{
    [Fact]
    public async Task Get_NothingBooked_ReturnsEmptyList()
    {
        var stock = await GetStockAsync();

        Assert.Equal(0, stock.GetArrayLength());
    }

    // The slice's required test: order, receipt, booking, then the right quantities.
    [Fact]
    public async Task Get_BookedReceipt_ReturnsArticleWithItsBatch()
    {
        await ReceiveAsync(Line("200301", 50, "B1120", "2027-02-20"));

        var stock = await GetStockAsync();

        var article = Assert.Single(stock.EnumerateArray());
        Assert.Equal("200301", article.GetProperty("articleNumber").GetString());
        Assert.Equal("Butter 250 g", article.GetProperty("articleName").GetString());
        Assert.Equal(50, article.GetProperty("quantity").GetInt32());

        var batch = Assert.Single(article.GetProperty("batches").EnumerateArray());
        Assert.Equal("B1120", batch.GetProperty("batchNumber").GetString());
        Assert.Equal("2027-02-20", batch.GetProperty("bestBeforeDate").GetString());
        Assert.Equal(50, batch.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Get_SameBatchInTwoReceipts_SumsOneBatch()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        await ReceiveAsync(Line("200101", 80, "J1201", "2027-01-10"));

        var stock = await GetStockAsync();

        Assert.Equal(["200101|J1201|2027-01-10|200"], Rows(stock));
        Assert.Equal(200, Assert.Single(stock.EnumerateArray()).GetProperty("quantity").GetInt32());
    }

    // Decision 2026-12-11: a typo in the date stays visible instead of being merged away.
    [Fact]
    public async Task Get_SameBatchWithTwoBestBeforeDates_ReturnsTwoBatches()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        await ReceiveAsync(Line("200101", 80, "J1201", "2027-01-01"));

        var stock = await GetStockAsync();

        Assert.Equal(
            ["200101|J1201|2027-01-01|80", "200101|J1201|2027-01-10|120"],
            Rows(stock));
        Assert.Equal(200, Assert.Single(stock.EnumerateArray()).GetProperty("quantity").GetInt32());
    }

    // Order: article number, then best-before date, then batch number.
    [Fact]
    public async Task Get_SeveralArticlesAndBatches_ReturnsThemSorted()
    {
        // Deliberately booked out of order.
        object[] lines =
        [
            Line("200301", 10, "B1120", "2027-01-05"),
            Line("200101", 20, "J1202", "2027-01-10"),
            Line("200101", 30, "J1203", "2027-01-08"),
            Line("200101", 40, "J1201", "2027-01-10"),
        ];

        string[] expected =
        [
            "200101|J1203|2027-01-08|30",
            "200101|J1201|2027-01-10|40",
            "200101|J1202|2027-01-10|20",
            "200301|B1120|2027-01-05|10"
        ];

        await ReceiveAsync(lines);
        var stock = await GetStockAsync();

        Assert.Equal(expected, Rows(stock));
    }

    [Fact]
    public async Task Get_BatchWithZeroStock_IsHidden()
    {
        await ReceiveAsync(
            Line("200101", 120, "J1201", "2027-01-10"),
            Line("200101", 30, "J1202", "2027-01-12"));
        await TakeEverythingAsync("200101", "J1201", new DateOnly(2027, 1, 10), 120);

        var stock = await GetStockAsync();

        // 200301 is the receipt that TakeEverythingAsync needs for its compensating line.
        Assert.Equal(
            ["200101|J1202|2027-01-12|30", "200301|B1120|2027-02-20|50"],
            Rows(stock));
        Assert.Equal(30, stock[0].GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Get_ArticleWithoutRemainingStock_IsHidden()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        await TakeEverythingAsync("200101", "J1201", new DateOnly(2027, 1, 10), 120);

        var stock = await GetStockAsync();

        Assert.Equal(["200301|B1120|2027-02-20|50"], Rows(stock));
    }

    [Fact]
    public async Task Get_DraftReceipt_IsNotCounted()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        await DraftAsync(Line("200101", 80, "J1201", "2027-01-10"));

        var stock = await GetStockAsync();

        Assert.Equal(["200101|J1201|2027-01-10|120"], Rows(stock));
    }

    private Task<JsonElement> GetStockAsync() => Client.GetFromJsonAsync<JsonElement>("/stock");

    private async Task TakeEverythingAsync(string article, string batch, DateOnly bestBefore, int quantity)
    {
        var otherReceipt = await ReceiveAsync(Line("200301", 50, "B1120", "2027-02-20"));
        await InsertMovementAsync(article, batch, bestBefore, -quantity, otherReceipt, DateTimeOffset.UtcNow);
    }

    // One text per batch, in the order of the response.
    private static string[] Rows(JsonElement stock) =>
        stock.EnumerateArray()
            .SelectMany(article => article.GetProperty("batches").EnumerateArray()
                .Select(batch => string.Join('|',
                    article.GetProperty("articleNumber").GetString(),
                    batch.GetProperty("batchNumber").GetString(),
                    batch.GetProperty("bestBeforeDate").GetString(),
                    batch.GetProperty("quantity").GetInt32())))
            .ToArray();
}
