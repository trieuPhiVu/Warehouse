using Warehouse.Domain.Common;

namespace Warehouse.Application.GoodsReceipts;

// Rules that need data from outside the aggregate, so Domain cannot check them itself.
public static class GoodsReceiptApplicationErrors
{
    public const string OrderNotFoundCode = "GoodsReceipt.OrderNotFound";
    public const string NotFoundCode = "GoodsReceipt.NotFound";

    public static Error OrderNotFound(Guid orderId) =>
        new(OrderNotFoundCode, $"Purchase order {orderId} does not exist.");

    public static Error NotFound(Guid id) =>
        new(NotFoundCode, $"Goods receipt {id} does not exist.");
}
