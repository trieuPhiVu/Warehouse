using Microsoft.EntityFrameworkCore;

namespace Warehouse.Infrastructure.Persistence;

public static class DbContextOptionsBuilderExtensions
{
    // The single place that decides how WarehouseDbContext talks to PostgreSQL.
    // The Api, the design-time factory and the tests all call this, so they can never
    // disagree about the provider or the naming convention (snake_case columns).
    public static DbContextOptionsBuilder UseWarehouseNpgsql(
        this DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();
}
