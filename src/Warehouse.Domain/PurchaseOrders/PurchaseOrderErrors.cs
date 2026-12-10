using Warehouse.Domain.Common;

namespace Warehouse.Domain.PurchaseOrders;

public static class PurchaseOrderErrors
{
    public const string NumberRequiredCode = "PurchaseOrder.NumberRequired";
    public const string NumberTooLongCode = "PurchaseOrder.NumberTooLong";
    public const string NoLinesCode = "PurchaseOrder.NoLines";
    public const string InvalidQuantityCode = "PurchaseOrder.InvalidQuantity";
    public const string UnknownArticleCode = "PurchaseOrder.UnknownArticle";
    public const string DuplicateArticleCode = "PurchaseOrder.DuplicateArticle";

    public static Error NumberRequired() =>
        new(NumberRequiredCode, "The order number is required.");

    public static Error NumberTooLong(int maxLength) =>
        new(NumberTooLongCode, $"The order number must not be longer than {maxLength} characters.");

    public static Error NoLines() =>
        new(NoLinesCode, "An order needs at least one line.");

    public static Error InvalidQuantity(string articleNumber, int quantity) =>
        new(InvalidQuantityCode, $"Quantity for article {articleNumber} must be greater than 0, was {quantity}.");

    public static Error UnknownArticle(string articleNumber) =>
        new(UnknownArticleCode, $"Article {articleNumber} does not exist.");

    public static Error DuplicateArticle(string articleNumber) =>
        new(DuplicateArticleCode, $"Article {articleNumber} appears on more than one line.");
}
