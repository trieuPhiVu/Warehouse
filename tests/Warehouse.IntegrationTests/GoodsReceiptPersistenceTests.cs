using Microsoft.EntityFrameworkCore;

using Testcontainers.PostgreSql;

using Warehouse.Domain.GoodsReceipts;
using Warehouse.Domain.PurchaseOrders;
using Warehouse.Domain.Stock;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// S05: goods receipts and the stock ledger on real PostgreSQL.
public sealed class GoodsReceiptPersistenceTests : IAsyncLifetime
{
    private static readonly Guid WeidenhofId = new("11111111-0000-0000-0000-000000000001");

    // Whole seconds and UTC: timestamptz stores microseconds and always returns UTC.
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset BookedAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task SaveAndRead_DraftReceipt_RoundTripsLines()
    {
        // Arrange and act
        var receipt = await SaveDraftAsync();

        // Assert: a fresh context, so nothing comes from the change tracker.
        await using var db = NewContext();
        var saved = await ReadAsync(db, receipt.Id);

        Assert.Equal(receipt.OrderId, saved.OrderId);
        Assert.Equal(GoodsReceiptStatus.Draft, saved.Status);
        Assert.Equal(CreatedAt, saved.CreatedAt);
        Assert.Null(saved.BookedAt);
        Assert.Equivalent(
            receipt.Lines.Select(l => new { l.Id, l.ArticleId, l.QuantityReceived, l.BatchNumber, l.BestBeforeDate }),
            saved.Lines.Select(l => new { l.Id, l.ArticleId, l.QuantityReceived, l.BatchNumber, l.BestBeforeDate }));
    }

    [Fact]
    public async Task Save_BookedReceipt_PersistsStatusAndMovements()
    {
        // Arrange and act
        var receipt = await SaveBookedAsync();

        // Assert
        await using var db = NewContext();
        var saved = await ReadAsync(db, receipt.Id);
        Assert.Equal(GoodsReceiptStatus.Booked, saved.Status);
        Assert.Equal(BookedAt, saved.BookedAt);

        var movements = await db.Set<StockMovement>().AsNoTracking()
            .OrderBy(m => m.BatchNumber)
            .ToListAsync();
        Assert.Equal(
            [("J1201", 120), ("J1202", 80)],
            movements.Select(m => (m.BatchNumber, m.QuantityDelta)));
        Assert.All(movements, m => Assert.Equal(receipt.Id, m.ReceiptId));
    }

    // Decision S05-3: the ledger is insert-only, enforced by SaveChanges.
    [Fact]
    public async Task SaveChanges_ModifiedMovement_ThrowsAndKeepsTheRow()
    {
        // Arrange
        await SaveBookedAsync();
        await using var db = NewContext();
        var movement = await db.Set<StockMovement>().FirstAsync(m => m.BatchNumber == "J1201");
        db.Entry(movement).Property(m => m.QuantityDelta).CurrentValue = 1;

        // Act and assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Equal(200, await StockAsync());
    }

    [Fact]
    public async Task SaveChanges_DeletedMovement_ThrowsAndKeepsTheRow()
    {
        // Arrange
        await SaveBookedAsync();
        await using var db = NewContext();
        var movement = await db.Set<StockMovement>().FirstAsync();
        db.Remove(movement);

        // Act and assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Equal(200, await StockAsync());
    }

    // Second line of defence behind Book(): two requests that both read "Draft" must not
    // both write the ledger, so the database allows one movement per receipt, article and batch.
    [Fact]
    public async Task SaveChanges_SameReceiptBookedFromTwoStaleCopies_RejectsTheSecond()
    {
        // Arrange: both contexts load the receipt while it is still a draft.
        var draft = await SaveDraftAsync();
        await using var firstDb = NewContext();
        await using var secondDb = NewContext();
        var first = await ReadForUpdateAsync(firstDb, draft.Id);
        var second = await ReadForUpdateAsync(secondDb, draft.Id);

        firstDb.AddRange(first.Book(BookedAt).Value);
        await firstDb.SaveChangesAsync();
        secondDb.AddRange(second.Book(BookedAt).Value);

        // Act and assert
        await Assert.ThrowsAsync<DbUpdateException>(() => secondDb.SaveChangesAsync());
        Assert.Equal(200, await StockAsync());
    }

    // Order 4500012345 and a draft receipt with two batches of the same yoghurt.
    private async Task<GoodsReceipt> SaveDraftAsync()
    {
        await using var db = NewContext();
        var catalogue = await db.Articles.AsNoTracking().ToListAsync();
        var order = PurchaseOrder.Create(
            "4500012345", WeidenhofId, [new("200101", 200)], catalogue, CreatedAt).Value;
        var receipt = GoodsReceipt.Create(
            order,
            [
                new("200101", 120, "J1201", new DateOnly(2027, 1, 10)),
                new("200101", 80, "J1202", new DateOnly(2026, 12, 20)),
            ],
            catalogue,
            CreatedAt).Value;

        db.Add(order);
        db.Add(receipt);
        await db.SaveChangesAsync();
        return receipt;
    }

    private async Task<GoodsReceipt> SaveBookedAsync()
    {
        var draft = await SaveDraftAsync();
        await using var db = NewContext();
        var receipt = await ReadForUpdateAsync(db, draft.Id);
        db.AddRange(receipt.Book(BookedAt).Value);
        await db.SaveChangesAsync();
        return receipt;
    }

    private async Task<int> StockAsync()
    {
        await using var db = NewContext();
        return await db.Set<StockMovement>().SumAsync(m => m.QuantityDelta);
    }

    private static Task<GoodsReceipt> ReadAsync(WarehouseDbContext db, Guid id) =>
        db.Set<GoodsReceipt>().AsNoTracking().Include(r => r.Lines).SingleAsync(r => r.Id == id);

    private static Task<GoodsReceipt> ReadForUpdateAsync(WarehouseDbContext db, Guid id) =>
        db.Set<GoodsReceipt>().Include(r => r.Lines).SingleAsync(r => r.Id == id);

    private WarehouseDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();
        builder.UseWarehouseNpgsql(_postgres.GetConnectionString());
        return new WarehouseDbContext(builder.Options);
    }
}
