using Warehouse.Domain.Common;

namespace Warehouse.Domain.Stock;

public static class Fefo
{
    // Compile-only stub so the tests can fail on behaviour; the real code follows in the next commit.
    public static Result<IReadOnlyList<BatchPick>> Allocate(
        string articleNumber, IReadOnlyCollection<StockBatch> batches, int quantity, DateOnly today) =>
        throw new NotImplementedException();
}
