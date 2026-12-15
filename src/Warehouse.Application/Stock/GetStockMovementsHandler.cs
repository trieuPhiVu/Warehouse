using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Common;
using Warehouse.Domain.Stock;

namespace Warehouse.Application.Stock;

// Exactly one of ReceiptId and IssueId is set, as Type says (ADR-005).
public sealed record StockMovementDto(
    StockMovementType Type,
    string BatchNumber,
    DateOnly BestBeforeDate,
    int QuantityDelta,
    Guid? ReceiptId,
    Guid? IssueId,
    DateTimeOffset CreatedAt);

public sealed class GetStockMovementsHandler(IApplicationDbContext db)
{
    public async Task<Result<IReadOnlyList<StockMovementDto>>> HandleAsync(
        string articleNumber, CancellationToken cancellationToken)
    {
        // First ask whether the article exists: an unknown article is a 404, while a known
        // article without movements is a valid, empty answer.
        var articleId = await db.Articles
            .AsNoTracking()
            .Where(a => a.Number == articleNumber)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (articleId is null)
        {
            return Result<IReadOnlyList<StockMovementDto>>.Failure(
                [StockApplicationErrors.ArticleNotFound(articleNumber)]);
        }

        // The ledger as it is, oldest first. Negative rows stay: the history shows every change.
        // Sort before Select, as in GetStockOverviewHandler.
        var query = db.StockMovements
            .Where(m => m.ArticleId == articleId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new StockMovementDto(
                m.Type, m.BatchNumber, m.BestBeforeDate, m.QuantityDelta, m.ReceiptId, m.IssueId, m.CreatedAt));

        var movements = await query.ToListAsync(cancellationToken);

        return Result<IReadOnlyList<StockMovementDto>>.Success(movements);
    }
}
