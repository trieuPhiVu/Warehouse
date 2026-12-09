using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Warehouse.Domain;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// Real PostgreSQL in a throwaway container (ADR-003): an in-memory provider
// would not run real migrations, constraints or transactions.
public sealed class MigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrate_EmptyDatabase_AppliesAllMigrations()
    {
        // Arrange: a brand-new container means an empty database.
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();
        builder.UseWarehouseNpgsql(_postgres.GetConnectionString());
        await using var db = new WarehouseDbContext(builder.Options);

        // Act
        await db.Database.MigrateAsync();

        // Assert: nothing left to apply, and the S02 tables exist with snake_case names.
        var pending = await db.Database.GetPendingMigrationsAsync();
        Assert.Empty(pending);

        var tables = await db.Database
            .SqlQuery<string>($"""
                SELECT table_name AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public'
                """)
            .ToListAsync();
        Assert.Contains("suppliers", tables);
        Assert.Contains("articles", tables);
    }

    [Fact]
    public async Task SaveAndRead_AfterMigration_RoundTripsArticleThroughSnakeCaseColumns()
    {
        // Arrange: migrated database. Reading and writing through EF uses the model's
        // column names, so it fails if the naming convention is not applied.
        var article = new Article { Id = Guid.NewGuid(), Number = "200101", Name = "Test article" };
        await using (var writeDb = NewContext())
        {
            await writeDb.Database.MigrateAsync();

            // Act
            writeDb.Articles.Add(article);
            await writeDb.SaveChangesAsync();
        }

        // Assert: read back with a fresh context so nothing comes from the change tracker.
        await using var readDb = NewContext();
        var saved = await readDb.Articles.AsNoTracking().SingleAsync();
        Assert.Equal(article.Id, saved.Id);
        Assert.Equal("200101", saved.Number);
        Assert.Equal("Test article", saved.Name);
    }

    private WarehouseDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();
        builder.UseWarehouseNpgsql(_postgres.GetConnectionString());
        return new WarehouseDbContext(builder.Options);
    }
}
