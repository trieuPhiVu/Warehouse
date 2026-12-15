using Warehouse.Application.GoodsIssues;
using Warehouse.Domain.GoodsIssues;

namespace Warehouse.Api.GoodsIssues;

// Everything is nullable: the body comes from outside and may leave anything out.
public sealed record CreateGoodsIssueRequest(
    string? CustomerName, IReadOnlyList<CreateGoodsIssueLineRequest?>? Lines);

public sealed record CreateGoodsIssueLineRequest(string? ArticleNumber, int Quantity);

public static class GoodsIssueEndpoints
{
    public static void MapGoodsIssueEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/goods-issues", async (
            CreateGoodsIssueRequest request,
            CreateGoodsIssueHandler handler,
            CancellationToken cancellationToken) =>
        {
            // Trimming is the Api's job, as for receipts; Domain matches exactly.
            var lines = (request.Lines ?? [])
                .Select(l => new GoodsIssueLineInput(l?.ArticleNumber?.Trim() ?? "", l?.Quantity ?? 0))
                .ToList();

            var result = await handler.HandleAsync(request.CustomerName?.Trim(), lines, cancellationToken);

            // GET /goods-issues/{id} comes after S07, so the Location does not resolve yet.
            return result.IsSuccess
                ? Results.Created($"/goods-issues/{result.Value}", new { id = result.Value })
                : result.Errors.ToProblem();
        });
    }
}
