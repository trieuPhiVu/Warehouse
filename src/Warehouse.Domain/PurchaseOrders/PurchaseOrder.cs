using Warehouse.Domain.Common;

namespace Warehouse.Domain.PurchaseOrders;

// What the caller asks for: an article by its business number and a quantity in selling units.
public sealed record PurchaseOrderLineInput(string ArticleNumber, int Quantity);

public sealed class PurchaseOrderLine
{
    internal PurchaseOrderLine(Guid id, Guid articleId, int quantityOrdered)
    {
        Id = id;
        ArticleId = articleId;
        QuantityOrdered = quantityOrdered;
    }

    public Guid Id { get; private set; }
    public Guid ArticleId { get; private set; }
    public int QuantityOrdered { get; private set; }
}

public sealed class PurchaseOrder
{
    // Also used by the EF mapping, so rule and column cannot drift apart.
    public const int NumberMaxLength = 20;

    private readonly List<PurchaseOrderLine> _lines = [];

    private PurchaseOrder(Guid id, string number, Guid supplierId, DateTimeOffset createdAt)
    {
        Id = id;
        Number = number;
        SupplierId = supplierId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string Number { get; private set; }
    public Guid SupplierId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<PurchaseOrderLine> Lines => _lines;

    // The only way to get a PurchaseOrder: it is valid or it does not exist.
    // knownArticles is the article catalogue, loaded by the caller; Domain never touches the database.
    // createdAt comes from the caller too (TimeProvider in Application), so Domain needs no clock.
    public static Result<PurchaseOrder> Create(
        string number,
        Guid supplierId,
        IReadOnlyList<PurchaseOrderLineInput> lines,
        IReadOnlyCollection<Article> knownArticles,
        DateTimeOffset createdAt)
    {
        // Collect every problem instead of returning on the first one (decision 2b).
        var errors = new List<Error>();

        if (string.IsNullOrWhiteSpace(number))
        {
            errors.Add(PurchaseOrderErrors.NumberRequired());
        }
        else if (number.Length > NumberMaxLength)
        {
            errors.Add(PurchaseOrderErrors.NumberTooLong(NumberMaxLength));
        }

        if (lines.Count == 0)
        {
            errors.Add(PurchaseOrderErrors.NoLines());
        }

        // One line per article (decision 1a), so S05 can compare receipt and order per article.
        var duplicates = lines
            .GroupBy(l => l.ArticleNumber, StringComparer.Ordinal)
            .Where(g => g.Count() > 1);

        foreach (var group in duplicates)
        {
            errors.Add(PurchaseOrderErrors.DuplicateArticle(group.Key));
        }

        // Ordinal: exact, culture-independent match; no trimming (decision 3a).
        var articlesByNumber = knownArticles.ToDictionary(a => a.Number, StringComparer.Ordinal);
        var order = new PurchaseOrder(Guid.NewGuid(), number, supplierId, createdAt);

        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
            {
                errors.Add(PurchaseOrderErrors.InvalidQuantity(line.ArticleNumber, line.Quantity));
            }

            if (!articlesByNumber.TryGetValue(line.ArticleNumber, out var article))
            {
                errors.Add(PurchaseOrderErrors.UnknownArticle(line.ArticleNumber));
                continue;
            }

            order._lines.Add(new PurchaseOrderLine(Guid.NewGuid(), article.Id, line.Quantity));
        }

        // The half-built order is thrown away on failure, so no caller ever sees an invalid one.
        return errors.Count == 0
            ? Result<PurchaseOrder>.Success(order)
            : Result<PurchaseOrder>.Failure(errors);
    }
}
