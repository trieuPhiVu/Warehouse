using Warehouse.Domain.Common;

namespace Warehouse.Application.Stock;

public static class StockApplicationErrors
{
    public const string ArticleNotFoundCode = "Stock.ArticleNotFound";

    public static Error ArticleNotFound(string articleNumber) =>
        new(ArticleNotFoundCode, $"Article {articleNumber} does not exist.");
}
