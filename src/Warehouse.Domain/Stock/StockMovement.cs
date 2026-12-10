namespace Warehouse.Domain.Stock;

// One line of the stock ledger. Insert-only: nothing here can be changed after creation.
public sealed class StockMovement
{
    internal StockMovement(
        Guid id,
        Guid articleId,
        string batchNumber,
        DateOnly bestBeforeDate,
        int quantityDelta,
        Guid receiptId,
        DateTimeOffset createdAt)
    {
        Id = id;
        ArticleId = articleId;
        BatchNumber = batchNumber;
        BestBeforeDate = bestBeforeDate;
        QuantityDelta = quantityDelta;
        ReceiptId = receiptId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public string BatchNumber { get; private set; }
    public DateOnly BestBeforeDate { get; private set; }
    public int QuantityDelta { get; private set; }
    public Guid ReceiptId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
