using Warehouse.Application.PurchaseOrders;
using Warehouse.Domain.PurchaseOrders;

namespace Warehouse.Api.PurchaseOrders;

// Everything is nullable: the body comes from outside and may leave anything out.
public sealed record CreatePurchaseOrderRequest(
    string? Number, Guid SupplierId, IReadOnlyList<CreatePurchaseOrderLineRequest?>? Lines);

public sealed record CreatePurchaseOrderLineRequest(string? ArticleNumber, int Quantity);

public static class PurchaseOrderEndpoints
{
    private const string GetRouteName = "GetPurchaseOrder";

    public static void MapPurchaseOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/purchase-orders", async (
            CreatePurchaseOrderRequest request,
            CreatePurchaseOrderHandler handler,
            CancellationToken cancellationToken) =>
        {
            // Cleaning up input is the Api's job (S03 decision 3a); Domain matches exactly.
            var lines = (request.Lines ?? [])
                .Select(l => new PurchaseOrderLineInput(l?.ArticleNumber?.Trim() ?? "", l?.Quantity ?? 0))
                .ToList();

            var result = await handler.HandleAsync(
                request.Number?.Trim() ?? "", request.SupplierId, lines, cancellationToken);

            return result.IsSuccess
                ? Results.CreatedAtRoute(GetRouteName, new { id = result.Value })
                : result.Errors.ToProblem();
        });

        app.MapGet("/purchase-orders/{id:guid}", async (
            Guid id,
            GetPurchaseOrderHandler handler,
            CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, cancellationToken);

            return result.IsSuccess ? Results.Ok(result.Value) : result.Errors.ToProblem();
        }).WithName(GetRouteName);
    }
}
