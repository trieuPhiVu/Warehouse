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
    public async Task Migrate_EmptyDatabase_SeedsSampleSuppliersAndArticles()
    {
        // Arrange
        await using var db = NewContext();

        // Act
        await db.Database.MigrateAsync();

        // Assert: the fake sample data from Domain-Lebensmittel.md.
        var suppliers = await db.Suppliers.AsNoTracking().Select(s => s.Name).ToListAsync();
        Assert.Equivalent(new[] { "Molkerei Weidenhof GmbH", "Mühle Rheintal GmbH" }, suppliers);

        var articles = await db.Articles.AsNoTracking()
            .ToDictionaryAsync(a => a.Number, a => a.Name);
        Assert.Equivalent(new Dictionary<string, string>
        {
            ["200101"] = "Naturjoghurt 500 g",
            ["200102"] = "Vollmilch 1 l",
            ["200301"] = "Butter 250 g",
            ["200201"] = "Weizenmehl Type 405, 1 kg",
            ["200202"] = "Haferflocken 500 g",
        }, articles);
    }

    [Fact]
    public async Task SaveAndRead_AfterMigration_RoundTripsArticleThroughSnakeCaseColumns()
    {
        // Arrange: migrated database. Reading and writing through EF uses the model's
        // column names, so it fails if the naming convention is not applied.
        var article = new Article { Id = Guid.NewGuid(), Number = "900001", Name = "Test article" };
        await using (var writeDb = NewContext())
        {
            await writeDb.Database.MigrateAsync();

            // Act
            writeDb.Articles.Add(article);
            await writeDb.SaveChangesAsync();
        }

        // Assert: read back with a fresh context so nothing comes from the change tracker.
        await using var readDb = NewContext();
        var saved = await readDb.Articles.AsNoTracking().SingleAsync(a => a.Id == article.Id);
        Assert.Equal(article.Id, saved.Id);
        Assert.Equal("900001", saved.Number);
        Assert.Equal("Test article", saved.Name);
    }

    private WarehouseDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();
        builder.UseWarehouseNpgsql(_postgres.GetConnectionString());
        return new WarehouseDbContext(builder.Options);
    }
}
