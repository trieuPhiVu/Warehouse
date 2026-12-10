using Microsoft.EntityFrameworkCore;

using Testcontainers.PostgreSql;

using Warehouse.Domain.PurchaseOrders;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// Proves EF Core can store and rebuild the PurchaseOrder aggregate even though it has
// a private constructor, private setters and a private _lines list. Checked here,
// directly against the DbContext, so a mapping bug is not mixed up with an API bug.
public sealed class PurchaseOrderPersistenceTests : IAsyncLifetime
{
    private static readonly Guid WeidenhofId = new("11111111-0000-0000-0000-000000000001");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task SaveAndRead_ValidOrder_RoundTripsOrderWithLines()
    {
        // Arrange: sample order 4500012345 (Domain-Lebensmittel.md), built from the
        // seeded catalogue the same way the Application layer will do it.
        // Whole seconds and UTC: timestamptz stores microseconds and always returns UTC.
        var createdAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.Zero);
        PurchaseOrder order;
        await using (var writeDb = NewContext())
        {
            await writeDb.Database.MigrateAsync();
            var catalogue = await writeDb.Articles.AsNoTracking().ToListAsync();
            order = PurchaseOrder.Create(
                "4500012345",
                WeidenhofId,
                [new("200101", 200), new("200102", 100), new("200301", 50)],
                catalogue,
                createdAt).Value;

            // Act
            writeDb.Set<PurchaseOrder>().Add(order);
            await writeDb.SaveChangesAsync();
        }

        // Assert: read back with a fresh context so nothing comes from the change tracker.
        await using var readDb = NewContext();
        var saved = await readDb.Set<PurchaseOrder>()
            .AsNoTracking()
            .Include(o => o.Lines)
            .SingleAsync(o => o.Id == order.Id);

        Assert.Equal("4500012345", saved.Number);
        Assert.Equal(WeidenhofId, saved.SupplierId);
        Assert.Equal(createdAt, saved.CreatedAt);
        // Equivalent ignores order: the database does not promise to return lines in insert order.
        Assert.Equivalent(
            order.Lines.Select(l => new { l.Id, l.ArticleId, l.QuantityOrdered }),
            saved.Lines.Select(l => new { l.Id, l.ArticleId, l.QuantityOrdered }));
    }

    private WarehouseDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();
        builder.UseWarehouseNpgsql(_postgres.GetConnectionString());
        return new WarehouseDbContext(builder.Options);
    }
}
