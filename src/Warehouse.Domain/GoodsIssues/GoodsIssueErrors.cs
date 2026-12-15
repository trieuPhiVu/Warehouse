using Warehouse.Domain.Common;

namespace Warehouse.Domain.GoodsIssues;

public static class GoodsIssueErrors
{
    public const string CustomerRequiredCode = "Issue.CustomerRequired";
    public const string NoLinesCode = "Issue.NoLines";
    public const string InvalidQuantityCode = "Issue.InvalidQuantity";
    public const string ArticleNotFoundCode = "Issue.ArticleNotFound";

    public static Error CustomerRequired() =>
        new(CustomerRequiredCode, "The customer name is required.");

    public static Error NoLines() =>
        new(NoLinesCode, "A goods issue needs at least one line.");

    public static Error InvalidQuantity(string articleNumber, int quantity) =>
        new(InvalidQuantityCode, $"Quantity for article {articleNumber} must be greater than 0, was {quantity}.");

    public static Error ArticleNotFound(string articleNumber) =>
        new(ArticleNotFoundCode, $"Article {articleNumber} does not exist.");
}
