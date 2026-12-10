using Warehouse.Domain.Common;

namespace Warehouse.Domain.GoodsReceipts;

public static class GoodsReceiptErrors
{
    public const string NoLinesCode = "GoodsReceipt.NoLines";
    public const string InvalidQuantityCode = "GoodsReceipt.InvalidQuantity";
    public const string BatchRequiredCode = "GoodsReceipt.BatchRequired";
    public const string BatchTooLongCode = "GoodsReceipt.BatchTooLong";
    public const string BestBeforeDateRequiredCode = "GoodsReceipt.BestBeforeDateRequired";
    public const string ArticleNotOnOrderCode = "GoodsReceipt.ArticleNotOnOrder";
    public const string DuplicateLineCode = "GoodsReceipt.DuplicateLine";
    public const string AlreadyBookedCode = "GoodsReceipt.AlreadyBooked";

    public static Error NoLines() =>
        new(NoLinesCode, "A goods receipt needs at least one line.");

    public static Error InvalidQuantity(string articleNumber, int quantity) =>
        new(InvalidQuantityCode, $"Quantity for article {articleNumber} must be greater than 0, was {quantity}.");

    public static Error BatchRequired(string articleNumber) =>
        new(BatchRequiredCode, $"The batch number for article {articleNumber} is required.");

    public static Error BatchTooLong(string articleNumber, int maxLength) =>
        new(BatchTooLongCode, $"The batch number for article {articleNumber} must not be longer than {maxLength} characters.");

    public static Error BestBeforeDateRequired(string articleNumber) =>
        new(BestBeforeDateRequiredCode, $"The best-before date for article {articleNumber} is required.");

    public static Error ArticleNotOnOrder(string articleNumber) =>
        new(ArticleNotOnOrderCode, $"Article {articleNumber} is not on the purchase order.");

    public static Error DuplicateLine(string articleNumber, string batchNumber) =>
        new(DuplicateLineCode, $"Article {articleNumber} with batch {batchNumber} appears on more than one line.");

    public static Error AlreadyBooked(Guid receiptId) =>
        new(AlreadyBookedCode, $"Goods receipt {receiptId} is already booked.");
}
