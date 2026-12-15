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

        app.MapGet("/stock/{articleNumber}/movements", async (
            string articleNumber,
            GetStockMovementsHandler handler,
            CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(articleNumber, cancellationToken);

            return result.IsSuccess ? Results.Ok(result.Value) : result.Errors.ToProblem();
        });
    }
}
