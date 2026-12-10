using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Warehouse.Application;
using Warehouse.Infrastructure.Persistence;

namespace Warehouse.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<WarehouseDbContext>(options =>
            options.UseWarehouseNpgsql(connectionString));

        // Resolve the interface to the same scoped instance, so one request has one
        // change tracker and one unit of work.
        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<WarehouseDbContext>());

        return services;
    }
}
