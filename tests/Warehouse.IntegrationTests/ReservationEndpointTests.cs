using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Warehouse.IntegrationTests;

// S08: POST /reservations and DELETE /reservations/{id} over real HTTP and real PostgreSQL.
// A reservation holds stock per batch without touching the ledger (ADR-006); issues and
// GET /stock work on "available" = ledger sum minus active reservations.
public sealed class ReservationEndpointTests : StockEndpointTestBase
{
    // Pin "today" before the batches' best-before dates (2027), so the tests do not age.
    public ReservationEndpointTests() =>
        Clock.SetUtcNow(new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero));

    // ----- Reserving -----

    [Fact]
    public async Task Post_WithinAvailable_ReturnsCreatedWithLocationAndReservedBatch()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await ReserveAsync("200101", 50);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/reservations/{id}", response.Headers.Location?.ToString());
        var line = Assert.Single(body.GetProperty("lines").EnumerateArray());
        Assert.Equal("J1201", line.GetProperty("batchNumber").GetString());
        Assert.Equal("2027-01-10", line.GetProperty("bestBeforeDate").GetString());
        Assert.Equal(50, line.GetProperty("quantity").GetInt32());
    }

    // Received in the "wrong" order on purpose: FEFO looks at the date, not at arrival.
    [Fact]
    public async Task Post_QuantityNeedsTwoBatches_ReservesEarliestBestBeforeFirst()
    {
        await ReceiveAsync(Line("200101", 80, "J1202", "2027-01-12"));
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await ReserveAsync("200101", 150);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lines = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines");
        Assert.Equal(["J1201", "J1202"], lines.EnumerateArray().Select(l => l.GetProperty("batchNumber").GetString()));
        Assert.Equal([120, 30], lines.EnumerateArray().Select(l => l.GetProperty("quantity").GetInt32()));
        Assert.Equal(2, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM reservation_lines"""));
    }

    // The ledger stays "what is physically on the shelf" (ADR-006, option A).
    [Fact]
    public async Task Post_Reservation_WritesNoLedgerRow()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        var ledgerBefore = await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements""");

        var response = await ReserveAsync("200101", 50);

        // Without this, a missing route (404) would pass the test for the wrong reason.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(ledgerBefore, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM stock_movements"""));
        Assert.Equal(120, await QuantityAsync("200101"));
    }

    [Fact]
    public async Task Post_BatchExpired_SkipsItAndReservesNextBatch()
    {
        await ReceiveAsync(Line("200101", 100, "OLD", "2026-12-20"));
        await ReceiveAsync(Line("200101", 100, "NEW", "2027-02-01"));
        Clock.SetUtcNow(new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.Zero));

        var response = await ReserveAsync("200101", 30);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lines = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines");
        Assert.Equal("NEW", Assert.Single(lines.EnumerateArray()).GetProperty("batchNumber").GetString());
    }

    // ----- Rejections -----

    // The required test of the slice.
    [Fact]
    public async Task Post_ExceedsAvailable_Returns409StockInsufficientAndWritesNothing()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var response = await ReserveAsync("200101", 121);

        var message = await AssertInsufficientAsync(response);
        Assert.Contains("121", message);
        Assert.Contains("120 available", message);
        Assert.Equal(0, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM reservations"""));
        Assert.Equal(0, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM reservation_lines"""));
    }

    // Stock is there, but another reservation already holds it.
    [Fact]
    public async Task Post_ExceedsBecauseOfOtherReservation_Returns409WithAvailableLeft()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        Assert.Equal(HttpStatusCode.Created, (await ReserveAsync("200101", 80)).StatusCode);

        var response = await ReserveAsync("200101", 30);

        var message = await AssertInsufficientAsync(response);
        Assert.Contains("20 available", message);
    }

    [Fact]
    public async Task Post_QuantityNotPositive_Returns400InvalidQuantity()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        await AssertBadRequestAsync(await ReserveAsync("200101", 0), "Reservation.InvalidQuantity");
        await AssertBadRequestAsync(await ReserveAsync("200101", -5), "Reservation.InvalidQuantity");
    }

    // The article is in the body, so a wrong number is a 400, not a 404 (as for issues).
    [Fact]
    public async Task Post_UnknownArticle_Returns400ArticleNotFound()
    {
        var response = await ReserveAsync("999999", 5);

        await AssertBadRequestAsync(response, "Reservation.ArticleNotFound");
    }

    // ----- Reserved stock is not issued to others -----

    [Fact]
    public async Task PostGoodsIssue_NeedsReservedStock_Returns409WithAvailableLeft()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        await ReserveAsync("200101", 70);

        var response = await IssueAsync("Gasthaus Zur Linde", IssueLine("200101", 40));

        var message = await AssertInsufficientAsync(response);
        Assert.Contains("30 available", message);
        Assert.Equal(100, await QuantityAsync("200101"));
    }

    // FEFO runs on what is available: the early batch is held, so the issue takes the next one.
    [Fact]
    public async Task PostGoodsIssue_EarliestBatchReserved_TakesNextBatch()
    {
        await ReceiveAsync(Line("200101", 10, "EARLY", "2027-01-10"));
        await ReceiveAsync(Line("200101", 20, "LATER", "2027-01-20"));
        await ReserveAsync("200101", 10);

        var response = await IssueAsync("Café Morgenrot", IssueLine("200101", 5));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var batches = await StockBatchesAsync("200101");
        Assert.Equal(10, batches["EARLY"].GetProperty("quantity").GetInt32());
        Assert.Equal(15, batches["LATER"].GetProperty("quantity").GetInt32());
    }

    // ----- GET /stock -----

    [Fact]
    public async Task GetStock_WithReservation_ShowsReservedAndAvailablePerBatch()
    {
        await ReceiveAsync(Line("200101", 80, "J1202", "2027-01-12"));
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));
        await ReserveAsync("200101", 150);

        var batches = await StockBatchesAsync("200101");

        Assert.Equal((120, 120, 0), Numbers(batches["J1201"]));
        Assert.Equal((80, 30, 50), Numbers(batches["J1202"]));
    }

    [Fact]
    public async Task GetStock_WithoutReservation_ReservedIsZeroAndAvailableEqualsQuantity()
    {
        await ReceiveAsync(Line("200101", 120, "J1201", "2027-01-10"));

        var batches = await StockBatchesAsync("200101");

        Assert.Equal((120, 0, 120), Numbers(batches["J1201"]));
    }

    // ----- Cancelling -----

    [Fact]
    public async Task Delete_ActiveReservation_Returns204AndReleasesStock()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        var id = await ReserveIdAsync("200101", 80);

        var response = await Client.DeleteAsync($"/reservations/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var batch = (await StockBatchesAsync("200101"))["J1201"];
        Assert.Equal((100, 0, 100), Numbers(batch));
        Assert.Equal(HttpStatusCode.Created, (await IssueAsync("Kita Sonnenblume", IssueLine("200101", 100))).StatusCode);
    }

    // Cancelling changes the status, the rows stay (ADR-006): the history is complete.
    [Fact]
    public async Task Delete_ActiveReservation_KeepsRowsAndSetsStatusCancelled()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        var id = await ReserveIdAsync("200101", 80);

        await Client.DeleteAsync($"/reservations/{id}");

        Assert.Equal(1, await ScalarAsync(
            """SELECT count(*)::int AS "Value" FROM reservations WHERE status = 'Cancelled'"""));
        Assert.Equal(1, await ScalarAsync("""SELECT count(*)::int AS "Value" FROM reservation_lines"""));
    }

    [Fact]
    public async Task Delete_AlreadyCancelled_Returns409AlreadyCancelled()
    {
        await ReceiveAsync(Line("200101", 100, "J1201", "2027-01-10"));
        var id = await ReserveIdAsync("200101", 80);
        await Client.DeleteAsync($"/reservations/{id}");

        var response = await Client.DeleteAsync($"/reservations/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertSingleErrorAsync(response, "Reservation.AlreadyCancelled");
    }

    // An unmatched route also answers 404, so check the error code, not only the status.
    [Fact]
    public async Task Delete_UnknownId_Returns404ReservationNotFound()
    {
        var response = await Client.DeleteAsync($"/reservations/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertSingleErrorAsync(response, "Reservation.NotFound");
    }

    // ----- Helpers -----

    private Task<HttpResponseMessage> ReserveAsync(string article, int quantity) =>
        Client.PostAsJsonAsync("/reservations", new { articleNumber = article, quantity });

    private async Task<Guid> ReserveIdAsync(string article, int quantity)
    {
        var response = await ReserveAsync(article, quantity);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<Dictionary<string, JsonElement>> StockBatchesAsync(string article)
    {
        var stock = await Client.GetFromJsonAsync<JsonElement>("/stock");
        return stock.EnumerateArray()
            .Where(a => a.GetProperty("articleNumber").GetString() == article)
            .SelectMany(a => a.GetProperty("batches").EnumerateArray())
            .ToDictionary(b => b.GetProperty("batchNumber").GetString()!);
    }

    private async Task<int> QuantityAsync(string article) =>
        (await StockBatchesAsync(article)).Values.Sum(b => b.GetProperty("quantity").GetInt32());

    // Same order as the expectations read: on the shelf, held by reservations, still available.
    private static (int Quantity, int Reserved, int Available) Numbers(JsonElement batch) =>
        (batch.GetProperty("quantity").GetInt32(),
         batch.GetProperty("reserved").GetInt32(),
         batch.GetProperty("available").GetInt32());

    private static async Task<string> AssertInsufficientAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await AssertSingleErrorAsync(response, "Stock.Insufficient");

        return error.Value[0].GetString()!;
    }

    private static async Task AssertBadRequestAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertSingleErrorAsync(response, code);
    }

    private static async Task<JsonProperty> AssertSingleErrorAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal(code, error.Name);

        return error;
    }
}
