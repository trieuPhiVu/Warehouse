using Microsoft.EntityFrameworkCore;

namespace Warehouse.Application.Stock;

public sealed record StockArticleDto(
    string ArticleNumber,
    string ArticleName,
    int Quantity,
    IReadOnlyList<StockBatchDto> Batches);

// Quantity is what is on the shelf (ledger sum); Available = Quantity - Reserved (ADR-006).
public sealed record StockBatchDto(
    string BatchNumber, DateOnly BestBeforeDate, int Quantity, int Reserved, int Available);

// No Result type: reading the stock has no business error, an empty list is a valid answer.
public sealed class GetStockOverviewHandler(IApplicationDbContext db)
{
    // One row per batch, as the database returns it.
    private sealed record StockRow(
        Guid ArticleId,
        string ArticleNumber,
        string ArticleName,
        string BatchNumber,
        DateOnly BestBeforeDate,
        int Quantity);

    public async Task<IReadOnlyList<StockArticleDto>> HandleAsync(CancellationToken cancellationToken)
    {
        // Everything up to ToListAsync becomes one SQL query, so PostgreSQL does the adding.
        // A batch is (article, batch number, best-before date): two dates stay two rows.
        var query = db.StockMovements
            .Join(db.Articles, m => m.ArticleId, a => a.Id,
                (m, a) => new { ArticleId = a.Id, a.Number, a.Name, m.BatchNumber, m.BestBeforeDate, m.QuantityDelta })
            .GroupBy(x => new { x.ArticleId, x.Number, x.Name, x.BatchNumber, x.BestBeforeDate })
            // "!= 0", not "> 0": a negative batch would be a bug and must stay visible.
            .Where(g => g.Sum(x => x.QuantityDelta) != 0)
            .OrderBy(g => g.Key.Number)
            .ThenBy(g => g.Key.BestBeforeDate)
            .ThenBy(g => g.Key.BatchNumber)
            // Sort before this: EF cannot sort by the properties of a record it has just built.
            .Select(g => new StockRow(
                g.Key.ArticleId,
                g.Key.Number,
                g.Key.Name,
                g.Key.BatchNumber,
                g.Key.BestBeforeDate,
                g.Sum(x => x.QuantityDelta)));

        var rows = await query.ToListAsync(cancellationToken);
        var reserved = await AvailableStock.ReservedAsync(db, null, cancellationToken);

        // Only nests the rows under their article. LINQ keeps the order the database chose.
        return rows
            .GroupBy(r => (r.ArticleNumber, r.ArticleName))
            .Select(article => new StockArticleDto(
                article.Key.ArticleNumber,
                article.Key.ArticleName,
                article.Sum(r => r.Quantity),
                article
                    .Select(r =>
                    {
                        var held = reserved.GetValueOrDefault(new BatchKey(r.ArticleId, r.BatchNumber, r.BestBeforeDate));
                        return new StockBatchDto(r.BatchNumber, r.BestBeforeDate, r.Quantity, held, r.Quantity - held);
                    })
                    .ToList()))
            .ToList();
    }
}
