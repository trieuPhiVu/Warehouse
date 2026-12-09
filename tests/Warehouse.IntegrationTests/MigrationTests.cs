using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

// Real PostgreSQL in a throwaway container (ADR-003): an in-memory provider
// would not run real migrations, constraints or transactions.
public sealed class MigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrate_EmptyDatabase_AppliesAllMigrations()
    {
        // Arrange: a brand-new container means an empty database.
        var options = new DbContextOptionsBuilder<WarehouseDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new WarehouseDbContext(options);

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
}
