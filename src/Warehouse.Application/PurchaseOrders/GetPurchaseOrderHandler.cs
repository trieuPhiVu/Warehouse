using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;

namespace Warehouse.Application.PurchaseOrders;

public sealed record PurchaseOrderDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseOrderLineDto> Lines);

public sealed record PurchaseOrderLineDto(string ArticleNumber, int QuantityOrdered);

public sealed class GetPurchaseOrderHandler(IApplicationDbContext db)
{
    public async Task<Result<PurchaseOrderDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await db.PurchaseOrders
            .AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            return Result<PurchaseOrderDto>.Failure([PurchaseOrderApplicationErrors.NotFound(id)]);
        }

        // A line stores ArticleId; clients speak in article numbers.
        var articleIds = order.Lines.Select(l => l.ArticleId).ToList();
        var numbers = await db.Articles
            .AsNoTracking()
            .Where(a => articleIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.Number, cancellationToken);

        var lines = order.Lines
            .Select(l => new PurchaseOrderLineDto(numbers[l.ArticleId], l.QuantityOrdered))
            .OrderBy(l => l.ArticleNumber, StringComparer.Ordinal)
            .ToList();

        return Result<PurchaseOrderDto>.Success(
            new PurchaseOrderDto(order.Id, order.Number, order.SupplierId, order.CreatedAt, lines));
    }
}
