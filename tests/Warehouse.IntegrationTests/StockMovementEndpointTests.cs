using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Warehouse.IntegrationTests;

// S06: GET /stock/{articleNumber}/movements, the ledger of one article.
public sealed class StockMovementEndpointTests : StockEndpointTestBase
{
    [Fact]
    public async Task Get_BookedReceipt_ReturnsItsMovement()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var receiptId = await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var movements = await GetMovementsAsync("200101");

        var movement = Assert.Single(movements.EnumerateArray());
        Assert.Equal("J1201", movement.GetProperty("batchNumber").GetString());
        Assert.Equal("2027-01-10", movement.GetProperty("bestBeforeDate").GetString());
        Assert.Equal(120, movement.GetProperty("quantityDelta").GetInt32());
        Assert.Equal(receiptId, movement.GetProperty("receiptId").GetGuid());
        Assert.InRange(
            movement.GetProperty("createdAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow.AddSeconds(1));
    }

    // The last row written carries the oldest time: only sorting by createdAt puts it first.
    // A used-up batch stays in the history, unlike in GET /stock.
    [Fact]
    public async Task Get_SeveralMovements_ReturnsThemByTimeIncludingNegativeOnes()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        var other = await ReceiveAsync(Line("200301", 50, "B1120", "2027-02-20"));
        await InsertMovementAsync(
            "200101", "J1201", new DateOnly(2027, 1, 10), -120, other,
            new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var movements = await GetMovementsAsync("200101");

        Assert.Equal([-120, 120], Deltas(movements));
    }

    [Fact]
    public async Task Get_OtherArticlesAndDrafts_AreNotListed()
    {
        await ReceiveAsync(
            Line("200101", 120, "J1201", "2027-01-10"),
            Line("200301", 50, "B1120", "2027-02-20"));
        await DraftAsync(Line("200101", 80, "J1202", "2027-01-12"));

        var movements = await GetMovementsAsync("200101");

        Assert.Equal([120], Deltas(movements));
    }

    [Fact]
    public async Task Get_ArticleWithoutMovements_ReturnsEmptyList()
    {
        var movements = await GetMovementsAsync("200102");

        Assert.Equal(0, movements.GetArrayLength());
    }

    // An unmatched route also answers 404, so the error code is checked too.
    [Fact]
    public async Task Get_UnknownArticle_ReturnsNotFound()
    {
        var response = await Client.GetAsync("/stock/999001/movements");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var code = Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name;
        Assert.Equal("Stock.ArticleNotFound", code);
    }

    private Task<JsonElement> GetMovementsAsync(string article) =>
        Client.GetFromJsonAsync<JsonElement>($"/stock/{article}/movements");

    private static int[] Deltas(JsonElement movements) =>
        movements.EnumerateArray().Select(m => m.GetProperty("quantityDelta").GetInt32()).ToArray();
}
