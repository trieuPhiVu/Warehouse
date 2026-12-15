using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Warehouse.IntegrationTests;

// S07: POST /goods-issues over real HTTP and real PostgreSQL. Stock is built through the
// receipt endpoints, results are read from /stock, /stock/{article}/movements and the tables.
public sealed class GoodsIssueEndpointTests : StockEndpointTestBase
{
    // Pin "today" before the batches' best-before dates (2027), so the tests do not age.
    public GoodsIssueEndpointTests() =>
        Clock.SetUtcNow(new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero));

    // ----- Happy path -----

    [Fact]
    public async Task Post_StockAvailable_ReturnsCreatedWithLocationAndReducesStock()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 50));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.StartsWith("/goods-issues/", response.Headers.Location?.ToString());
        Assert.Equal(70, await QuantityAsync("200101"));
        Assert.Equal(new() { ["J1201"] = 70 }, await BatchesAsync("200101"));
    }

    [Fact]
    public async Task Post_IssuesWholeBatch_BatchAndArticleDisappearFromStock()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("Kita Sonnenblume", IssueLine("200101", 120));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stock = await Client.GetFromJsonAsync<JsonElement>("/stock");
        Assert.Equal(0, stock.GetArrayLength());
    }

    // Received in the "wrong" order on purpose: FEFO looks at the date, not at arrival.
    [Fact]
    public async Task Post_QuantityNeedsTwoBatches_TakesEarliestBestBeforeFirst()
    {
        await ReceiveAsync(Line("200101", 80, "J1202", "2027-01-12"));
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("Café Morgenrot", IssueLine("200101", 150));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new() { ["J1202"] = 50 }, await BatchesAsync("200101"));
        var taken = await IssueMovementsAsync("200101");
        Assert.Equal(["J1201", "J1202"], taken.Select(m => m.GetProperty("batchNumber").GetString()));
        Assert.Equal([-120, -30], taken.Select(m => m.GetProperty("quantityDelta").GetInt32()));
    }

    // ----- Ledger rows -----

    [Fact]
    public async Task Post_Issue_WritesNegativeMovementCopyingBatchAndBestBefore()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 50));

        var movement = Assert.Single(await IssueMovementsAsync("200101"));
        Assert.Equal("Issue", movement.GetProperty("type").GetString());
        Assert.Equal("J1201", movement.GetProperty("batchNumber").GetString());
        Assert.Equal("2027-01-10", movement.GetProperty("bestBeforeDate").GetString());
        Assert.Equal(-50, movement.GetProperty("quantityDelta").GetInt32());
        Assert.Equal(JsonValueKind.Null, movement.GetProperty("receiptId").ValueKind);
        var issueId = Guid.Parse(response.Headers.Location!.ToString().Split('/').Last());
        Assert.Equal(issueId, movement.GetProperty("issueId").GetGuid());
    }

    // The same facts at column level: issue_id filled, receipt_id empty.
    [Fact]
    public async Task Post_Issue_StoresIssueIdAndLeavesReceiptIdEmpty()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 50));

        Assert.Equal(1, await ScalarAsync("""
            SELECT count(*)::int AS "Value" FROM stock_movements
            WHERE quantity_delta < 0 AND issue_id IS NOT NULL AND receipt_id IS NULL
            """));
        Assert.Equal(1, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM goods_issues"""));
    }

    // Old rows keep their meaning: type Receipt, a receipt id and no issue id.
    [Fact]
    public async Task GetMovements_ReceiptRow_HasTypeReceiptAndNoIssueId()
    {
        var receiptId = await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var movements = await Client.GetFromJsonAsync<JsonElement>("/stock/200101/movements");

        var movement = Assert.Single(movements.EnumerateArray());
        Assert.Equal("Receipt", movement.GetProperty("type").GetString());
        Assert.Equal(receiptId, movement.GetProperty("receiptId").GetGuid());
        Assert.Equal(JsonValueKind.Null, movement.GetProperty("issueId").ValueKind);
    }

    // ----- Merging lines of one article -----

    [Fact]
    public async Task Post_SameArticleOnTwoLines_MergesThemAndNeverOverdrawsABatch()
    {
        await ReceiveAsync(
            Line("200101", 10, "A", "2027-01-10"),
            Line("200101", 20, "B", "2027-01-20"));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 5), IssueLine("200101", 8));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var taken = await IssueMovementsAsync("200101");
        Assert.Equal(["A", "B"], taken.Select(m => m.GetProperty("batchNumber").GetString()));
        Assert.Equal([-10, -3], taken.Select(m => m.GetProperty("quantityDelta").GetInt32()));
        Assert.Equal(new() { ["B"] = 17 }, await BatchesAsync("200101"));
    }

    // ----- Not enough stock: 409, nothing written -----

    [Fact]
    public async Task Post_MoreThanInStock_ReturnsConflictAndChangesNothing()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        var ledgerBefore = await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements""");

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 130));

        var message = await AssertInsufficientAsync(response);
        Assert.Contains("200101", message);
        Assert.Contains("130", message);
        Assert.Contains("120", message);
        await AssertNothingWrittenAsync(ledgerBefore);
        Assert.Equal(120, await QuantityAsync("200101"));
    }

    // The first line alone would succeed; the second is short, so the first writes nothing either.
    [Fact]
    public async Task Post_OneLineShort_WritesNothingForTheOtherLines()
    {
        await ReceiveAsync(
            Line("200101", 120, "J1201", "2027-01-10"),
            Line("200301", 50, "B1120", "2027-02-20"));
        var ledgerBefore = await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements""");

        var response = await IssueAsync(
            "Gasthaus Zur Linde", IssueLine("200101", 10), IssueLine("200301", 60));

        var message = await AssertInsufficientAsync(response);
        Assert.Contains("200301", message);
        await AssertNothingWrittenAsync(ledgerBefore);
        Assert.Equal(120, await QuantityAsync("200101"));
        Assert.Equal(50, await QuantityAsync("200301"));
    }

    // ----- Expiry, with a clock the test controls -----

    [Fact]
    public async Task Post_ExpiredBatch_IsSkippedAndNextBatchIsUsed()
    {
        await ReceiveAsync(
            Line("200101", 100, "OLD", "2027-01-10"),
            Line("200101", 50, "NEW", "2027-02-01"));
        Clock.SetUtcNow(new DateTimeOffset(2027, 1, 11, 8, 0, 0, TimeSpan.Zero));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 30));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new() { ["OLD"] = 100, ["NEW"] = 20 }, await BatchesAsync("200101"));
    }

    [Fact]
    public async Task Post_BatchExpiresToday_IsStillIssued()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        Clock.SetUtcNow(new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 30));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(70, await QuantityAsync("200101"));
    }

    [Fact]
    public async Task Post_OnlyExpiredBatchesLeft_ReturnsConflictAndChangesNothing()
    {
        await ReceiveAsync(Line("200101", 100, "OLD", "2027-01-10"));
        Clock.SetUtcNow(new DateTimeOffset(2027, 1, 11, 8, 0, 0, TimeSpan.Zero));
        var ledgerBefore = await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements""");

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 1));

        await AssertInsufficientAsync(response);
        await AssertNothingWrittenAsync(ledgerBefore);
    }

    // ----- Bad input: 400 with a code, nothing written -----

    [Fact]
    public async Task Post_BlankCustomerName_ReturnsBadRequest()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("  ", IssueLine("200101", 5));

        await AssertBadRequestAsync(response, "Issue.CustomerRequired");
    }

    [Fact]
    public async Task Post_NoLines_ReturnsBadRequest()
    {
        var response = await IssueAsync("Gasthaus Zur Linde");

        await AssertBadRequestAsync(response, "Issue.NoLines");
    }

    [Fact]
    public async Task Post_QuantityZero_ReturnsBadRequest()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 0));

        await AssertBadRequestAsync(response, "Issue.InvalidQuantity");
    }

    [Fact]
    public async Task Post_UnknownArticle_ReturnsBadRequest()
    {
        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("999001", 5));

        await AssertBadRequestAsync(response, "Issue.ArticleNotFound");
    }

    // ----- Helpers -----

    private async Task<JsonElement[]> StockAsync(string article)
    {
        var stock = await Client.GetFromJsonAsync<JsonElement>("/stock");
        return stock.EnumerateArray()
            .Where(a => a.GetProperty("articleNumber").GetString() == article)
            .ToArray();
    }

    private async Task<int> QuantityAsync(string article) =>
        (await StockAsync(article)).Select(a => a.GetProperty("quantity").GetInt32()).SingleOrDefault();

    private async Task<Dictionary<string, int>> BatchesAsync(string article) =>
        (await StockAsync(article))
            .SelectMany(a => a.GetProperty("batches").EnumerateArray())
            .ToDictionary(b => b.GetProperty("batchNumber").GetString()!, b => b.GetProperty("quantity").GetInt32());

    // Negative rows only, sorted by batch: rows of one issue share a timestamp, so the API order is not fixed.
    private async Task<JsonElement[]> IssueMovementsAsync(string article)
    {
        var movements = await Client.GetFromJsonAsync<JsonElement>($"/stock/{article}/movements");
        return movements.EnumerateArray()
            .Where(m => m.GetProperty("quantityDelta").GetInt32() < 0)
            .OrderBy(m => m.GetProperty("batchNumber").GetString(), StringComparer.Ordinal)
            .ToArray();
    }

    // An unmatched route also answers 404, so the status alone proves little: check the code.
    private static async Task<string> AssertInsufficientAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal("Stock.Insufficient", error.Name);

        return error.Value[0].GetString()!;
    }

    private static async Task AssertBadRequestAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }

    // A rejected issue leaves no goods_issue, no goods_issue_lines and no new ledger row.
    private async Task AssertNothingWrittenAsync(int ledgerBefore)
    {
        Assert.Equal(ledgerBefore, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements"""));
        Assert.Equal(0, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM goods_issues"""));
        Assert.Equal(0, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM goods_issue_lines"""));
    }
}
