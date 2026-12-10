using Warehouse.Domain.Common;
using Warehouse.Domain.PurchaseOrders;
using Warehouse.Domain.Stock;

namespace Warehouse.Domain.GoodsReceipts;

// What the caller reports for one line of the delivery. BestBeforeDate is nullable
// because the input may leave it out; a stored line always has one.
public sealed record GoodsReceiptLineInput(
    string ArticleNumber, int Quantity, string BatchNumber, DateOnly? BestBeforeDate);

public enum GoodsReceiptStatus
{
    Draft,  // Entwurf
    Booked, // Gebucht
}

public sealed class GoodsReceiptLine
{
    private GoodsReceiptLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public int QuantityReceived { get; private set; }
    public string BatchNumber { get; private set; } = "";
    public DateOnly BestBeforeDate { get; private set; }
}

public sealed class GoodsReceipt
{
    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public GoodsReceiptStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? BookedAt { get; private set; }
    public IReadOnlyList<GoodsReceiptLine> Lines => _lines;

    public static Result<GoodsReceipt> Create(
        PurchaseOrder order,
        IReadOnlyList<GoodsReceiptLineInput> lines,
        IReadOnlyCollection<Article> knownArticles,
        DateTimeOffset createdAt) =>
        throw new NotImplementedException();

    // Draft -> Booked. Returns the movements to append to the stock ledger.
    public Result<IReadOnlyList<StockMovement>> Book(DateTimeOffset bookedAt) =>
        throw new NotImplementedException();
}
