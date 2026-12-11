using Microsoft.Extensions.DependencyInjection;

using Warehouse.Application.GoodsReceipts;
using Warehouse.Application.PurchaseOrders;

namespace Warehouse.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<CreatePurchaseOrderHandler>();
        services.AddScoped<GetPurchaseOrderHandler>();
        services.AddScoped<CreateGoodsReceiptHandler>();
        services.AddScoped<BookGoodsReceiptHandler>();

        return services;
    }
}
