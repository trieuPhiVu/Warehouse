using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Warehouse.Infrastructure.Persistence;

// Used only by `dotnet ef` at design time, so migrations can be generated
// without starting the Api. `migrations add` never connects to the database.
internal sealed class WarehouseDbContextFactory : IDesignTimeDbContextFactory<WarehouseDbContext>
{
    public WarehouseDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WarehouseDbContext>()
            .UseNpgsql("Host=localhost;Database=warehouse_design_time")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new WarehouseDbContext(options);
    }
}
