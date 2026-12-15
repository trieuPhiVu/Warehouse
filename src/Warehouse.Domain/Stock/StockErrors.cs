using Warehouse.Domain.Common;

namespace Warehouse.Domain.Stock;

public static class StockErrors
{
    public const string InsufficientCode = "Stock.Insufficient";

    public static Error Insufficient(string articleNumber, int needed, int available) =>
        new(InsufficientCode, $"Article {articleNumber}: {needed} needed, {available} available.");
}
