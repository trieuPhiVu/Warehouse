using Microsoft.Extensions.DependencyInjection;

using Warehouse.Application.GoodsIssues;
using Warehouse.Application.GoodsReceipts;
using Warehouse.Application.PurchaseOrders;
using Warehouse.Application.Reservations;
using Warehouse.Application.Stock;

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
        services.AddScoped<CreateGoodsIssueHandler>();
        services.AddScoped<CreateReservationHandler>();
        services.AddScoped<CancelReservationHandler>();
        services.AddScoped<GetStockOverviewHandler>();
        services.AddScoped<GetStockMovementsHandler>();

        return services;
    }
}
