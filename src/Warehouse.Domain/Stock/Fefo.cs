using Warehouse.Domain.Common;

namespace Warehouse.Domain.Stock;

public static class Fefo
{
    // First Expired, First Out: take from the batch that expires first (ADR/Domain rule 2).
    // batches belong to ONE article. A batch is expired when its best-before date is
    // before today; a batch that expires today can still be issued.
    public static Result<IReadOnlyList<BatchPick>> Allocate(
        string articleNumber, IReadOnlyCollection<StockBatch> batches, int quantity, DateOnly today)
    {
        // Only batches that can still be issued: not expired and not empty. Ordinal compares
        // batch numbers by character code, so the order is the same on every machine.
        var usable = batches.Where(b => b.BestBeforeDate >= today && b.Quantity > 0)
            .OrderBy(b => b.BestBeforeDate)
            .ThenBy(b => b.BatchNumber, StringComparer.Ordinal)
            .ToList();

        // Expired stock is not counted, so the error never promises stock that cannot be issued.
        var available = usable.Sum(s => s.Quantity);
        if (available < quantity)
        {
            return Result<IReadOnlyList<BatchPick>>.Failure(
                [StockErrors.Insufficient(articleNumber, quantity, available)]);
        }

        // Stock is enough, so walking the sorted batches always ends with remaining == 0.
        var picks = new List<BatchPick>();
        var remaining = quantity;
        foreach (var stockbatch in usable)
        {
            var take = Math.Min(remaining, stockbatch.Quantity);
            picks.Add(new BatchPick(stockbatch.BatchNumber, stockbatch.BestBeforeDate, take));
            remaining -= take;

            if (remaining == 0)
            {
                break;
            }
        }

        return Result<IReadOnlyList<BatchPick>>.Success(picks);
    }
}
