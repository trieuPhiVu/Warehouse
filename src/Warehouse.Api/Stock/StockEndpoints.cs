using Warehouse.Application.Stock;

namespace Warehouse.Api.Stock;

public static class StockEndpoints
{
    public static void MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/stock", async (
            GetStockOverviewHandler handler,
            CancellationToken cancellationToken) =>
            Results.Ok(await handler.HandleAsync(cancellationToken)));
    }
}
