using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;
using Warehouse.Domain.GoodsReceipts;

namespace Warehouse.Application.GoodsReceipts;

public sealed class CreateGoodsReceiptHandler(IApplicationDbContext db, TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(
        Guid orderId,
        IReadOnlyList<GoodsReceiptLineInput> lines,
        CancellationToken cancellationToken)
    {
        // Without the order there is nothing to compare the lines with.
        var order = await db.PurchaseOrders
            .AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return Result<Guid>.Failure([GoodsReceiptApplicationErrors.OrderNotFound(orderId)]);
        }

        var articleNumbers = lines.Select(l => l.ArticleNumber).Distinct().ToList();
        var articles = await db.Articles
            .AsNoTracking()
            .Where(a => articleNumbers.Contains(a.Number))
            .ToListAsync(cancellationToken);

        var receipt = GoodsReceipt.Create(order, lines, articles, clock.GetUtcNow());
        if (receipt.IsFailure)
        {
            return Result<Guid>.Failure(receipt.Errors);
        }

        db.GoodsReceipts.Add(receipt.Value);
        await db.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(receipt.Value.Id);
    }
}
