using Microsoft.EntityFrameworkCore;

using Warehouse.Application.Stock;
using Warehouse.Domain.Common;
using Warehouse.Domain.GoodsIssues;
using Warehouse.Domain.Stock;

namespace Warehouse.Application.GoodsIssues;

public sealed class CreateGoodsIssueHandler(IApplicationDbContext db, TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(
        string? customerName,
        IReadOnlyList<GoodsIssueLineInput> lines,
        CancellationToken cancellationToken)
    {
        // Reading the stock and writing the negative rows happen in ONE Serializable
        // transaction (ADR-007). Otherwise two requests could both see 10 pieces and both
        // take 8. Returning without CommitAsync rolls back, so a rejected issue writes nothing.
        // A serialization failure (40001) is not retried here; that is S09.
        await using var transaction = await db.BeginSerializableTransactionAsync(cancellationToken);

        var articleNumbers = lines.Select(l => l.ArticleNumber).Distinct().ToList();
        var articles = await db.Articles
            .AsNoTracking()
            .Where(a => articleNumbers.Contains(a.Number))
            .ToListAsync(cancellationToken);

        // Stock per batch = ledger sum (added up by PostgreSQL, ADR-002) minus active
        // reservations (ADR-006): reserved goods are not issued to anyone else, and FEFO
        // runs on what is left. Read in the same Serializable transaction as the write.
        var articleIds = articles.Select(a => a.Id).ToList();
        var stock = await AvailableStock.ForArticlesAsync(db, articleIds, cancellationToken);

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var issue = GoodsIssue.Create(customerName, lines, articles, stock, today, now);
        if (issue.IsFailure)
        {
            return Result<Guid>.Failure(issue.Errors);
        }

        db.GoodsIssues.Add(issue.Value);
        db.StockMovements.AddRange(issue.Value.ToMovements());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<Guid>.Success(issue.Value.Id);
    }
}
