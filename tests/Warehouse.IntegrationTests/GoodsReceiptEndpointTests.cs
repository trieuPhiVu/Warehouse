using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Testcontainers.PostgreSql;

using Warehouse.Domain.GoodsReceipts;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// S05: POST /goods-receipts and POST /goods-receipts/{id}/book over real HTTP and real
// PostgreSQL. As for purchase orders, requests are anonymous objects and responses raw
// JSON, so the tests pin down the wire contract. Stock is summed directly from the
// ledger because GET /stock only arrives in S06.
public sealed class GoodsReceiptEndpointTests : IAsyncLifetime
{
    private const string WeidenhofId = "11111111-0000-0000-0000-000000000001";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = ApiFactory.Create(_postgres.GetConnectionString(), migrateOnStartup: true);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    // ----- Creating a draft -----

    [Fact]
    public async Task Post_ValidReceipt_ReturnsCreatedDraftWithoutStock()
    {
        // Arrange
        var orderId = await CreateOrderAsync();

        // Act
        var response = await PostReceiptAsync(orderId, Line("200101", 120, "J1201"));

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = await ReadIdAsync(response);
        Assert.Equal(GoodsReceiptStatus.Draft, await StatusAsync(id));
        Assert.Equal(0, await StockAsync());
    }

    // Criterion 3: a line without batch or best-before date is rejected, nothing is saved.
    [Fact]
    public async Task Post_LineWithoutBatchAndBestBeforeDate_ReturnsBadRequestAndSavesNothing()
    {
        var orderId = await CreateOrderAsync();

        var response = await PostReceiptAsync(orderId, new { articleNumber = "200101", quantity = 120 });

        await AssertProblem(response, HttpStatusCode.BadRequest,
            "GoodsReceipt.BatchRequired",
            "GoodsReceipt.BestBeforeDateRequired");
        Assert.Equal(0, await ReceiptCountAsync());
    }

    [Fact]
    public async Task Post_UnknownOrder_ReturnsBadRequest()
    {
        var response = await PostReceiptAsync(Guid.NewGuid(), Line("200101", 120, "J1201"));

        await AssertProblem(response, HttpStatusCode.BadRequest, "GoodsReceipt.OrderNotFound");
    }

    // Trimming is the API's job: " J1201 " and "J1201" must not become two batches.
    [Fact]
    public async Task Post_InputWithSurroundingSpaces_IsTrimmed()
    {
        var orderId = await CreateOrderAsync();

        var response = await PostReceiptAsync(orderId, Line(" 200101 ", 120, " J1201 "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var receipt = await db.GoodsReceipts.Include(r => r.Lines).SingleAsync();
        Assert.Equal("J1201", Assert.Single(receipt.Lines).BatchNumber);
    }

    // ----- Booking -----

    // Criterion 1: a draft of 50 butter, booked, gives a stock of 50.
    [Fact]
    public async Task Book_DraftReceipt_AddsStock()
    {
        var id = await CreateDraftAsync(Line("200301", 50, "B1120"));

        var response = await BookAsync(id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(GoodsReceiptStatus.Booked, await StatusAsync(id));
        Assert.Equal(50, await StockAsync());
    }

    // Criterion 2: booking again is rejected and the stock stays the same.
    [Fact]
    public async Task Book_Twice_ReturnsConflictAndKeepsStock()
    {
        var id = await CreateDraftAsync(Line("200101", 120, "J1201"));
        Assert.Equal(HttpStatusCode.NoContent, (await BookAsync(id)).StatusCode);

        var second = await BookAsync(id);

        await AssertProblem(second, HttpStatusCode.Conflict, "GoodsReceipt.AlreadyBooked");
        Assert.Equal(120, await StockAsync());
    }

    [Fact]
    public async Task Book_UnknownId_ReturnsNotFound()
    {
        var response = await BookAsync(Guid.NewGuid());

        await AssertProblem(response, HttpStatusCode.NotFound, "GoodsReceipt.NotFound");
    }

    // Criterion 4: the database itself refuses the second movement, in the middle of booking.
    [Fact]
    public async Task Book_FailureWhileWritingMovements_LeavesDraftWithoutStock()
    {
        var id = await CreateDraftAsync(
            Line("200101", 120, "J1201"),
            Line("200101", 80, "BOOM"));
        await ExecuteSqlAsync("""
            CREATE FUNCTION fail_on_boom() RETURNS trigger LANGUAGE plpgsql AS
            $$ BEGIN IF NEW.batch_number = 'BOOM' THEN RAISE EXCEPTION 'boom'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER fail_on_boom BEFORE INSERT ON stock_movements
            FOR EACH ROW EXECUTE FUNCTION fail_on_boom();
            """);

        var response = await BookAsync(id);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(GoodsReceiptStatus.Draft, await StatusAsync(id));
        Assert.Equal(0, await StockAsync());
    }

    // Decision S05-2: of two simultaneous requests one books, the other gets 409.
    // Several rounds, because two requests do not overlap every time.
    [Fact]
    public async Task Book_TwoRequestsAtOnce_BooksOnceAndReturnsOneConflict()
    {
        var orderId = await CreateOrderAsync();

        for (var round = 1; round <= 5; round++)
        {
            var created = await PostReceiptAsync(orderId, Line("200101", 10, $"R{round}"));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var id = await ReadIdAsync(created);

            var responses = await Task.WhenAll(BookAsync(id), BookAsync(id));

            Assert.Equal(
                [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
                responses.Select(r => r.StatusCode).Order());
            Assert.Equal(10 * round, await StockAsync());
        }
    }

    // ----- Helpers -----

    private static object Line(string article, int quantity, string batch) =>
        new { articleNumber = article, quantity, batchNumber = batch, bestBeforeDate = "2027-01-10" };

    private async Task<Guid> CreateOrderAsync()
    {
        var response = await _client.PostAsJsonAsync("/purchase-orders", new
        {
            number = "4500012345",
            supplierId = WeidenhofId,
            lines = new[]
            {
                new { articleNumber = "200101", quantity = 200 },
                new { articleNumber = "200301", quantity = 50 },
            },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var order = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        return order.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> PostReceiptAsync(Guid orderId, params object[] lines) =>
        _client.PostAsJsonAsync("/goods-receipts", new { orderId, lines });

    private async Task<Guid> CreateDraftAsync(params object[] lines)
    {
        var response = await PostReceiptAsync(await CreateOrderAsync(), lines);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadIdAsync(response);
    }

    private Task<HttpResponseMessage> BookAsync(Guid receiptId) =>
        _client.PostAsync($"/goods-receipts/{receiptId}/book", content: null);

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<T> QueryAsync<T>(Func<WarehouseDbContext, Task<T>> query)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<WarehouseDbContext>());
    }

    private Task<int> StockAsync() =>
        QueryAsync(db => db.StockMovements.SumAsync(m => m.QuantityDelta));

    private Task<int> ReceiptCountAsync() => QueryAsync(db => db.GoodsReceipts.CountAsync());

    private Task<GoodsReceiptStatus> StatusAsync(Guid id) =>
        QueryAsync(db => db.GoodsReceipts.Where(r => r.Id == id).Select(r => r.Status).SingleAsync());

    private Task<int> ExecuteSqlAsync(string sql) =>
        QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql));

    private static async Task AssertProblem(
        HttpResponseMessage response, HttpStatusCode status, params string[] errorCodes)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var actual = problem.GetProperty("errors").EnumerateObject().Select(p => p.Name);
        Assert.Equal(errorCodes.Order(), actual.Order());
    }
}
