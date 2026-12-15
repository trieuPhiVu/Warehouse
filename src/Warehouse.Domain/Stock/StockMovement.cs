namespace Warehouse.Domain.Stock;

// Why a ledger row exists. Stored as text (see StockMovementConfiguration).
public enum StockMovementType
{
    Receipt, // Wareneingang: positive, comes from a booked goods receipt
    Issue,   // Warenausgang: negative, comes from a goods issue
}

// One line of the stock ledger. Insert-only: nothing here can be changed after creation.
// Every row has exactly one source: a receipt (ReceiptId) or an issue (IssueId), never both.
public sealed class StockMovement
{
    // Private on purpose: the two factories below are the only ways to build a row,
    // so a row with both ids, or none, cannot be created in code.
    private StockMovement(
        Guid id,
        Guid articleId,
        StockMovementType type,
        string batchNumber,
        DateOnly bestBeforeDate,
        int quantityDelta,
        Guid? receiptId,
        Guid? issueId,
        DateTimeOffset createdAt)
    {
        Id = id;
        ArticleId = articleId;
        Type = type;
        BatchNumber = batchNumber;
        BestBeforeDate = bestBeforeDate;
        QuantityDelta = quantityDelta;
        ReceiptId = receiptId;
        IssueId = issueId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public StockMovementType Type { get; private set; }
    public string BatchNumber { get; private set; }
    public DateOnly BestBeforeDate { get; private set; }
    public int QuantityDelta { get; private set; }
    public Guid? ReceiptId { get; private set; }
    public Guid? IssueId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal static StockMovement ForReceipt(
        Guid id, Guid articleId, string batchNumber, DateOnly bestBeforeDate,
        int quantityReceived, Guid receiptId, DateTimeOffset createdAt) =>
        new(id, articleId, StockMovementType.Receipt, batchNumber, bestBeforeDate,
            quantityReceived, receiptId, issueId: null, createdAt);

    // The caller passes the quantity taken (positive); the ledger stores it as a negative delta.
    internal static StockMovement ForIssue(
        Guid id, Guid articleId, string batchNumber, DateOnly bestBeforeDate,
        int quantityTaken, Guid issueId, DateTimeOffset createdAt) =>
        new(id, articleId, StockMovementType.Issue, batchNumber, bestBeforeDate,
            -quantityTaken, receiptId: null, issueId, createdAt);
}
