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
    internal GoodsReceiptLine(
        Guid id, Guid articleId, int quantityReceived, string batchNumber, DateOnly bestBeforeDate)
    {
        Id = id;
        ArticleId = articleId;
        QuantityReceived = quantityReceived;
        BatchNumber = batchNumber;
        BestBeforeDate = bestBeforeDate;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public int QuantityReceived { get; private set; }
    public string BatchNumber { get; private set; }
    public DateOnly BestBeforeDate { get; private set; }
}

public sealed class GoodsReceipt
{
    public const int BatchNumberMaxLength = 20;

    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt(Guid id, Guid orderId, DateTimeOffset createdAt)
    {
        Id = id;
        OrderId = orderId;
        Status = GoodsReceiptStatus.Draft;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public GoodsReceiptStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? BookedAt { get; private set; }
    public IReadOnlyList<GoodsReceiptLine> Lines => _lines;

    // knownArticles is loaded by the caller, as in PurchaseOrder.Create.
    // Surplus, shortage and a short best-before date are accepted on purpose (S05-4).
    public static Result<GoodsReceipt> Create(
        PurchaseOrder order,
        IReadOnlyList<GoodsReceiptLineInput> lines,
        IReadOnlyCollection<Article> knownArticles,
        DateTimeOffset createdAt)
    {
        var errors = new List<Error>();

        if (lines.Count == 0)
        {
            errors.Add(GoodsReceiptErrors.NoLines());
        }

        // One line per (article, batch). Blank batches are reported as missing, not as duplicates.
        var duplicates = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.BatchNumber))
            .GroupBy(l => (l.ArticleNumber, l.BatchNumber))
            .Where(g => g.Count() > 1);

        foreach (var group in duplicates)
        {
            errors.Add(GoodsReceiptErrors.DuplicateLine(group.Key.ArticleNumber, group.Key.BatchNumber));
        }

        var articlesByNumber = knownArticles.ToDictionary(a => a.Number, StringComparer.Ordinal);
        var orderedArticleIds = order.Lines.Select(l => l.ArticleId).ToHashSet();
        var receipt = new GoodsReceipt(Guid.NewGuid(), order.Id, createdAt);

        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
            {
                errors.Add(GoodsReceiptErrors.InvalidQuantity(line.ArticleNumber, line.Quantity));
            }

            if (string.IsNullOrWhiteSpace(line.BatchNumber))
            {
                errors.Add(GoodsReceiptErrors.BatchRequired(line.ArticleNumber));
            }
            else if (line.BatchNumber.Length > BatchNumberMaxLength)
            {
                errors.Add(GoodsReceiptErrors.BatchTooLong(line.ArticleNumber, BatchNumberMaxLength));
            }

            if (line.BestBeforeDate is null)
            {
                errors.Add(GoodsReceiptErrors.BestBeforeDateRequired(line.ArticleNumber));
            }

            if (!articlesByNumber.TryGetValue(line.ArticleNumber, out var article)
                || !orderedArticleIds.Contains(article.Id))
            {
                errors.Add(GoodsReceiptErrors.ArticleNotOnOrder(line.ArticleNumber));
                continue;
            }

            if (line.BestBeforeDate is { } bestBeforeDate)
            {
                receipt._lines.Add(new GoodsReceiptLine(
                    Guid.NewGuid(), article.Id, line.Quantity, line.BatchNumber, bestBeforeDate));
            }
        }

        // As in PurchaseOrder: a half-built receipt never leaves this method.
        return errors.Count == 0
            ? Result<GoodsReceipt>.Success(receipt)
            : Result<GoodsReceipt>.Failure(errors);
    }

    // Draft -> Booked. Returns the movements to append to the stock ledger.
    public Result<IReadOnlyList<StockMovement>> Book(DateTimeOffset bookedAt)
    {
        if (Status == GoodsReceiptStatus.Booked)
        {
            return Result<IReadOnlyList<StockMovement>>.Failure([GoodsReceiptErrors.AlreadyBooked(Id)]);
        }
        Status = GoodsReceiptStatus.Booked;
        BookedAt = bookedAt;
        var movements = _lines.Select(line =>
            StockMovement.ForReceipt(Guid.NewGuid(), line.ArticleId, line.BatchNumber,
                line.BestBeforeDate, line.QuantityReceived, Id, bookedAt)).ToList();
        return Result<IReadOnlyList<StockMovement>>.Success(movements);
    }
}
