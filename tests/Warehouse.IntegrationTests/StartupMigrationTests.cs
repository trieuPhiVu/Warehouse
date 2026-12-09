using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.IntegrationTests;

public sealed class StartupMigrationTests
{
    [Fact]
    public async Task Startup_MigrateOnStartupEnabled_AppliesMigrationsToEmptyDatabase()
    {
        // Arrange: empty database, flag on (this is what docker compose does).
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await postgres.StartAsync();
        await using var factory = ApiFactory.Create(postgres.GetConnectionString(), migrateOnStartup: true);

        // Act: creating a client starts the host, which runs the startup migration.
        using var client = factory.CreateClient();

        // Assert
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var tables = await TableNamesAsync(db);
        Assert.Contains("suppliers", tables);
        Assert.Contains("articles", tables);
    }

    [Fact]
    public async Task Startup_MigrateOnStartupDisabled_LeavesDatabaseUntouched()
    {
        // Arrange: empty database, flag off (the default outside compose).
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await postgres.StartAsync();
        await using var factory = ApiFactory.Create(postgres.GetConnectionString(), migrateOnStartup: false);

        // Act
        using var client = factory.CreateClient();

        // Assert: the Api started but created no tables.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        Assert.DoesNotContain("suppliers", await TableNamesAsync(db));
    }

    private static Task<List<string>> TableNamesAsync(WarehouseDbContext db) =>
        db.Database
            .SqlQuery<string>($"""
                SELECT table_name AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public'
                """)
            .ToListAsync();
}
