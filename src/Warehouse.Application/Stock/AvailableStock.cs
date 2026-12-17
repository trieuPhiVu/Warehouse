using Microsoft.EntityFrameworkCore;

using Warehouse.Domain.Reservations;
using Warehouse.Domain.Stock;

namespace Warehouse.Application.Stock;

// A batch is (article, batch number, best-before date), the same key the ledger is grouped by.
public sealed record BatchKey(Guid ArticleId, string BatchNumber, DateOnly BestBeforeDate);

// The one place that knows "available = ledger sum - active reservations" (ADR-006).
// Reservation, goods issue and GET /stock all use it, so they cannot drift apart.
public static class AvailableStock
{
    // Quantity held by Active reservations per batch, added up by PostgreSQL.
    // articleIds = null means all articles (GET /stock).
    public static async Task<Dictionary<BatchKey, int>> ReservedAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid>? articleIds, CancellationToken cancellationToken)
    {
        var reservations = db.Reservations.Where(r => r.Status == ReservationStatus.Active);
        if (articleIds is not null)
        {
            reservations = reservations.Where(r => articleIds.Contains(r.ArticleId));
        }

        var rows = await reservations
            .SelectMany(r => r.Lines, (r, l) => new { r.ArticleId, l.BatchNumber, l.BestBeforeDate, l.Quantity })
            .GroupBy(x => new { x.ArticleId, x.BatchNumber, x.BestBeforeDate })
            .Select(g => new { g.Key.ArticleId, g.Key.BatchNumber, g.Key.BestBeforeDate, Reserved = g.Sum(x => x.Quantity) })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => new BatchKey(r.ArticleId, r.BatchNumber, r.BestBeforeDate), r => r.Reserved);
    }

    // Batches with something left to give: Quantity here is AVAILABLE, not the ledger sum.
    // Call it inside the Serializable transaction that also writes, so both reads and the
    // write are checked together.
    public static async Task<List<StockBatch>> ForArticlesAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> articleIds, CancellationToken cancellationToken)
    {
        var onHand = await db.StockMovements
            .Where(m => articleIds.Contains(m.ArticleId))
            .GroupBy(m => new { m.ArticleId, m.BatchNumber, m.BestBeforeDate })
            .Where(g => g.Sum(m => m.QuantityDelta) > 0)
            .Select(g => new StockBatch(
                g.Key.ArticleId, g.Key.BatchNumber, g.Key.BestBeforeDate, g.Sum(m => m.QuantityDelta)))
            .ToListAsync(cancellationToken);

        var reserved = await ReservedAsync(db, articleIds, cancellationToken);

        return onHand
            .Select(b => b with
            {
                Quantity = b.Quantity - reserved.GetValueOrDefault(new BatchKey(b.ArticleId, b.BatchNumber, b.BestBeforeDate)),
            })
            .Where(b => b.Quantity > 0)
            .ToList();
    }
}
