using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Testcontainers.PostgreSql;

using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// Shared setup for the S06 stock endpoints. Stock is built the way a user builds it
// (order, receipt, booking over HTTP). Only outgoing quantities are inserted with SQL,
// because goods issues do not exist yet.
public abstract class StockEndpointTestBase : IAsyncLifetime
{
    private const string WeidenhofId = "11111111-0000-0000-0000-000000000001";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    private WebApplicationFactory<Program> _factory = null!;
    private Guid? _orderId;

    protected HttpClient Client { get; private set; } = null!;

    // "Today" for the Api under test; tests move it to expire batches.
    protected TestClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = ApiFactory.Create(_postgres.GetConnectionString(), migrateOnStartup: true, clock: Clock);
        Client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected static object Line(string article, int quantity, string batch, string bestBefore) =>
        new { articleNumber = article, quantity, batchNumber = batch, bestBeforeDate = bestBefore };

    // A receipt that stays a draft.
    protected async Task<Guid> DraftAsync(params object[] lines)
    {
        var orderId = _orderId ??= await CreateOrderAsync();
        var response = await Client.PostAsJsonAsync("/goods-receipts", new { orderId, lines });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    // A booked receipt, so its quantities are in the ledger.
    protected async Task<Guid> ReceiveAsync(params object[] lines)
    {
        var id = await DraftAsync(lines);
        var response = await Client.PostAsync($"/goods-receipts/{id}/book", content: null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        return id;
    }

    protected static object IssueLine(string article, int quantity) => new { articleNumber = article, quantity };

    protected Task<HttpResponseMessage> IssueAsync(string customer, params object[] lines) =>
        Client.PostAsJsonAsync("/goods-issues", new { customerName = customer, lines });

    // One number from the database, for checks the API does not expose. The SQL is written
    // by the tests themselves and must name the column "Value".
    protected async Task<int> ScalarAsync(string sql)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();

        return await db.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    // receiptId must be a receipt without a movement for this article and batch (unique index).
    protected async Task InsertMovementAsync(
        string article, string batch, DateOnly bestBefore, int delta, Guid receiptId, DateTimeOffset createdAt)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();

        var inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO stock_movements
                (id, article_id, batch_number, best_before_date, quantity_delta, receipt_id, created_at)
            SELECT gen_random_uuid(), id, {batch}, {bestBefore}, {delta}, {receiptId}, {createdAt}
            FROM articles WHERE number = {article}
            """);

        Assert.Equal(1, inserted);
    }

    private async Task<Guid> CreateOrderAsync()
    {
        var response = await Client.PostAsJsonAsync("/purchase-orders", new
        {
            number = "4500012345",
            supplierId = WeidenhofId,
            lines = new[]
            {
                new { articleNumber = "200101", quantity = 200 },
                new { articleNumber = "200102", quantity = 100 },
                new { articleNumber = "200301", quantity = 50 },
            },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var order = await Client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        return order.GetProperty("id").GetGuid();
    }
}
