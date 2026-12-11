using Warehouse.Application.GoodsReceipts;
using Warehouse.Domain.GoodsReceipts;

namespace Warehouse.Api.GoodsReceipts;

// Everything is nullable: the body comes from outside and may leave anything out.
public sealed record CreateGoodsReceiptRequest(
    Guid OrderId, IReadOnlyList<CreateGoodsReceiptLineRequest?>? Lines);

public sealed record CreateGoodsReceiptLineRequest(
    string? ArticleNumber, int Quantity, string? BatchNumber, DateOnly? BestBeforeDate);

public static class GoodsReceiptEndpoints
{
    public static void MapGoodsReceiptEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/goods-receipts", async (
            CreateGoodsReceiptRequest request,
            CreateGoodsReceiptHandler handler,
            CancellationToken cancellationToken) =>
        {
            // Trimming is the Api's job (decision 3a); Domain matches exactly.
            var lines = (request.Lines ?? [])
                .Select(l => new GoodsReceiptLineInput(
                    l?.ArticleNumber?.Trim() ?? "",
                    l?.Quantity ?? 0,
                    l?.BatchNumber?.Trim() ?? "",
                    l?.BestBeforeDate))
                .ToList();

            var result = await handler.HandleAsync(request.OrderId, lines, cancellationToken);

            // No GET for a receipt yet, so the body carries the id the client needs to book it.
            return result.IsSuccess
                ? Results.Created($"/goods-receipts/{result.Value}", new { id = result.Value })
                : result.Errors.ToProblem();
        });

        app.MapPost("/goods-receipts/{id:guid}/book", async (
            Guid id,
            BookGoodsReceiptHandler handler,
            CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, cancellationToken);

            return result.IsSuccess ? Results.NoContent() : result.Errors.ToProblem();
        });
    }
}
