namespace Warehouse.Domain.GoodsReceipts;

public static class GoodsReceiptErrors
{
    public const string NoLinesCode = "GoodsReceipt.NoLines";
    public const string InvalidQuantityCode = "GoodsReceipt.InvalidQuantity";
    public const string BatchRequiredCode = "GoodsReceipt.BatchRequired";
    public const string BestBeforeDateRequiredCode = "GoodsReceipt.BestBeforeDateRequired";
    public const string ArticleNotOnOrderCode = "GoodsReceipt.ArticleNotOnOrder";
    public const string DuplicateLineCode = "GoodsReceipt.DuplicateLine";
    public const string AlreadyBookedCode = "GoodsReceipt.AlreadyBooked";
}
