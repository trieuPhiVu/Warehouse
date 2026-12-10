using Warehouse.Domain.Common;

namespace Warehouse.Application.PurchaseOrders;

// Rules that need data from outside the aggregate, so Domain cannot check them itself.
public static class PurchaseOrderApplicationErrors
{
    public const string SupplierNotFoundCode = "PurchaseOrder.SupplierNotFound";
    public const string DuplicateNumberCode = "PurchaseOrder.DuplicateNumber";
    public const string NotFoundCode = "PurchaseOrder.NotFound";

    public static Error SupplierNotFound(Guid supplierId) =>
        new(SupplierNotFoundCode, $"Supplier {supplierId} does not exist.");

    public static Error DuplicateNumber(string number) =>
        new(DuplicateNumberCode, $"An order with number {number} already exists.");

    public static Error NotFound(Guid id) =>
        new(NotFoundCode, $"Purchase order {id} does not exist.");
}
